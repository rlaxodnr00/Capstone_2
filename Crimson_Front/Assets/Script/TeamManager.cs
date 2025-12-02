using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// 캐릭터 선택 정보 로딩, 팀 배정, 스폰을 담당하는 매니저입니다.
/// </summary>
public class TeamManager : MonoBehaviourPunCallbacks
{
    private const string LogPrefix = "[CharacterManager]";
    private const string PropCharSelection = "CS";
    private const string PropMapSeed = "MapSeed";
    private const string TeamPropKey = "TeamSide";
    private const float MapSeedWaitDuration = 1.0f;
    private const string PropSpawnedCharacterViews = "SpawnedCharacterViews";
    // AllTestScene 전용: 플레이어별 준비 상태 플래그
    private const string PropAllTestReady = "RdyAllTest";

    [Serializable]
    public class CharacterPrefabEntry
    {
        [Tooltip("캐릭터 선택 시 매핑되는 ID 값")]
        public int characterId;

        [Tooltip("Resources 폴더 내 경로 (예: Characters/Warrior)")]
        public string resourcePath;
    }

    public enum TeamSide
    {
        Blue = 0,
        Red = 1
    }

    [Header("캐릭터 프리팹 매핑")]
    [Tooltip("캐릭터 ID와 Resources 경로 매핑 리스트")]
    [SerializeField] private List<CharacterPrefabEntry> characterPrefabs = new();

    [Header("스폰 마커 설정")]
    [Tooltip("블루팀(왼쪽) 스폰 마커 부모")]
    public Transform leftSpawnMarkerRoot;

    [Tooltip("레드팀(오른쪽) 스폰 마커 부모")]
    public Transform rightSpawnMarkerRoot;

    [Tooltip("자동 탐색 시 왼쪽 스폰 마커 이름")]
    public string leftSpawnMarkerName = "LeftSpawn";

    [Tooltip("자동 탐색 시 오른쪽 스폰 마커 이름")]
    public string rightSpawnMarkerName = "RightSpawn";

    [Header("팀/스폰 타임아웃")]
    [SerializeField] private float teamAssignTimeout = 5f;
    [SerializeField] private float spawnTimeout = 10f;

    private readonly Dictionary<int, int[]> playerSelections = new();
    private readonly Dictionary<int, TeamSide> playerTeams = new();
    private readonly List<Transform> blueTeamSpawnMarkers = new();
    private readonly List<Transform> redTeamSpawnMarkers = new();
    private readonly List<GameObject> spawnedCharacters = new();
    private readonly List<int> spawnedCharacterViewIds = new();

    private readonly Dictionary<int, string> characterPrefabLookup = new();
    private readonly Dictionary<TeamSide, int> spawnIndices = new();

    private TeamSide myTeamSide = TeamSide.Blue;
    private bool teamsInitialized;
    private int expectedCharacterCount;

    public IReadOnlyDictionary<int, int[]> PlayerSelections => playerSelections;
    public IReadOnlyDictionary<int, TeamSide> PlayerTeams => playerTeams;

    // 자동 오케스트레이션은 BattleManager가 수행합니다.
    // TeamManager는 더블 스폰을 방지하기 위해 Start에서 아무 것도 하지 않습니다.
    private void Awake()
    {
        BuildPrefabLookup();
    }

    private void BuildPrefabLookup()
    {
        characterPrefabLookup.Clear();
        foreach (var entry in characterPrefabs)
        {
            if (entry == null)
            {
                continue;
            }

            if (characterPrefabLookup.ContainsKey(entry.characterId))
            {
                Debug.LogWarning($"{LogPrefix} 중복된 캐릭터 ID가 감지되었습니다: {entry.characterId}");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.resourcePath))
            {
                Debug.LogWarning($"{LogPrefix} 캐릭터 ID {entry.characterId}의 Resources 경로가 비어 있습니다.");
                continue;
            }

            characterPrefabLookup.Add(entry.characterId, entry.resourcePath);
        }
    }

    #region 캐릭터 선택 정보 로딩

    public void LoadAndDisplayPlayerSelections()
    {
        playerSelections.Clear();
        expectedCharacterCount = 0;

        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning($"{LogPrefix} Photon 룸에 접속되어 있지 않습니다.");
            return;
        }

        Debug.Log("========== [AllTestScene] 씬 전환 - 캐릭터 선택 정보 확인 ==========");
        Debug.Log($"[AllTestScene] 현재 씬: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
        Debug.Log($"[AllTestScene] 룸 플레이어 수: {PhotonNetwork.CurrentRoom.PlayerCount}");

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PropCharSelection + player.ActorNumber;

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out var value) && value is int[] selection)
            {
                playerSelections[player.ActorNumber] = selection;
                expectedCharacterCount += selection.Length;

                if (player.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    Debug.Log($"[AllTestScene] 내 캐릭터 선택 정보 (Actor#{player.ActorNumber}): [{string.Join(", ", selection)}]");
                }
                else
                {
                    Debug.Log($"[AllTestScene] 상대 캐릭터 선택 정보 (Actor#{player.ActorNumber}): [{string.Join(", ", selection)}]");
                }
            }
            else
            {
                Debug.LogError($"[AllTestScene] Actor#{player.ActorNumber} 캐릭터 선택 정보 없음!");
            }
        }

        Debug.Log($"========== 총 {playerSelections.Count}명의 플레이어 선택 로드 완료 ==========");

        if (playerSelections.TryGetValue(PhotonNetwork.LocalPlayer.ActorNumber, out var mySelection) && mySelection.Length > 0)
        {
            Debug.Log($"[AllTestScene] 총 {mySelection.Length}개의 캐릭터를 선택했습니다.");
        }
        else
        {
            Debug.LogWarning("[AllTestScene] 내 캐릭터 선택값이 없습니다. Inspector에서 기본 설정을 확인해주세요.");
        }
    }

    public int[] GetCharactersForPlayer(int actorNumber)
    {
        return actorNumber != -1 && playerSelections.TryGetValue(actorNumber, out var value)
            ? value
            : Array.Empty<int>();
    }

    #endregion

    #region 맵/팀 준비

    public IEnumerator WaitForMapReady()
    {
        // 맵 시드가 룸 커스텀 프로퍼티에 설정될 때까지 대기
        float timer = 0f;
        while (timer < MapSeedWaitDuration && PhotonNetwork.InRoom && !PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PropMapSeed))
        {
            timer += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }

        ApplySeedToGenerator();

        // Markers 오브젝트가 생성될 때까지 대기
        float timeout = 8f;
        float elapsed = 0f;
        while (elapsed < timeout)
        {
            if (GameObject.Find("Markers") != null)
            {
                break;
            }

            elapsed += 0.2f;
            yield return new WaitForSeconds(0.2f);
        }
    }

    // AllTestScene: 로컬 준비 상태 설정
    private void SetAllTestReady(bool ready)
    {
        if (!PhotonNetwork.InRoom) return;
        Hashtable props = new Hashtable
        {
            { PropAllTestReady, ready }
        };
        PhotonNetwork.LocalPlayer.SetCustomProperties(props);
    }

    // AllTestScene: 모든 플레이어가 준비를 마쳤는지 확인
    private bool AreAllPlayersAllTestReady()
    {
        if (!PhotonNetwork.InRoom) return false;
        foreach (var p in PhotonNetwork.CurrentRoom.Players.Values)
        {
            if (!p.CustomProperties.ContainsKey(PropAllTestReady)) return false;
            if (!(p.CustomProperties[PropAllTestReady] is bool b) || !b) return false;
        }
        return true;
    }

    // AllTestScene: 최소 연출 시간(초) 보장 + 전원 준비 배리어
    private IEnumerator WaitForMinPresentationAndAllReady(float minSeconds)
    {
        float start = Time.unscaledTime;
        // 준비 배리어는 마스터/클라이언트 모두 동일하게 기다린다.
        while (true)
        {
            bool minElapsed = (Time.unscaledTime - start) >= minSeconds;
            bool everyoneReady = AreAllPlayersAllTestReady();
            if (minElapsed && everyoneReady)
            {
                break;
            }
            yield return null;
        }
    }

    public void FindSpawnMarkers()
    {
        Debug.Log("[AllTestScene] ========== 스폰 마커 찾기 ==========");

        blueTeamSpawnMarkers.Clear();
        redTeamSpawnMarkers.Clear();

        // 우선순위 1: Inspector에서 지정한 루트 사용
        if (leftSpawnMarkerRoot != null)
        {
            foreach (Transform child in leftSpawnMarkerRoot)
            {
                blueTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] 블루팀(왼쪽) 스폰 마커 추가: {child.name} 위치: {child.position}");
            }
        }

        if (rightSpawnMarkerRoot != null)
        {
            foreach (Transform child in rightSpawnMarkerRoot)
            {
                redTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] 레드팀(오른쪽) 스폰 마커 추가: {child.name} 위치: {child.position}");
            }
        }

        // 우선순위 2: 이름 기반 자동 검색
        if (blueTeamSpawnMarkers.Count == 0)
        {
            GameObject leftMarker = GameObject.Find(leftSpawnMarkerName);
            if (leftMarker != null)
            {
                blueTeamSpawnMarkers.Add(leftMarker.transform);
                Debug.Log($"[AllTestScene] 자동 추가: 블루팀(왼쪽) 스폰 마커 '{leftSpawnMarkerName}' 위치: {leftMarker.transform.position}");
            }
        }

        if (redTeamSpawnMarkers.Count == 0)
        {
            GameObject rightMarker = GameObject.Find(rightSpawnMarkerName);
            if (rightMarker != null)
            {
                redTeamSpawnMarkers.Add(rightMarker.transform);
                Debug.Log($"[AllTestScene] 자동 추가: 레드팀(오른쪽) 스폰 마커 '{rightSpawnMarkerName}' 위치: {rightMarker.transform.position}");
            }
        }

        // 우선순위 3: Markers 오브젝트 하위에서 검색
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            GameObject markersRoot = GameObject.Find("Markers");
            if (markersRoot != null)
            {
                Debug.Log("[AllTestScene] 'Markers' GameObject 발견, 자식 탐색 중...");

                foreach (Transform child in markersRoot.transform)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers에서 추가: 블루팀(왼쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers에서 추가: 레드팀(오른쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                }
            }
        }

        // 우선순위 4: TilemapHillsGenerator의 spawnMarkersRoot에서 검색
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            //TilemapHillsGenerator generator = FindObjectOfType<TilemapHillsGenerator>();
            TilemapHillsGenerator generator = FindFirstObjectByType<TilemapHillsGenerator>();
            
            if (generator != null && generator.spawnMarkersRoot != null)
            {
                Debug.Log("[AllTestScene] TilemapHillsGenerator.spawnMarkersRoot에서 검색 중...");

                foreach (Transform child in generator.spawnMarkersRoot)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator에서 추가: 블루팀(왼쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator에서 추가: 레드팀(오른쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                }
            }
        }

        if (blueTeamSpawnMarkers.Count == 0 && redTeamSpawnMarkers.Count == 0)
        {
            Debug.LogWarning("[AllTestScene] 스폰 마커를 하나도 찾을 수 없습니다! 씬 구성을 확인해주세요.");
        }
        else
        {
            Debug.Log($"[AllTestScene] 스폰 마커 탐색 완료 - 블루: {blueTeamSpawnMarkers.Count}개, 레드: {redTeamSpawnMarkers.Count}개");
        }

        spawnIndices[TeamSide.Blue] = 0;
        spawnIndices[TeamSide.Red] = 0;
    }

    public IEnumerator EnsureTeamsAssigned()
    {
        teamsInitialized = CheckAllTeamsAssignedInternal();

        if (!teamsInitialized && PhotonNetwork.IsMasterClient)
        {
            AssignTeams();
        }

        float elapsed = 0f;
        while (!teamsInitialized && elapsed < teamAssignTimeout)
        {
            teamsInitialized = CheckAllTeamsAssignedInternal();
            if (teamsInitialized)
            {
                break;
            }

            elapsed += 0.2f;
            yield return new WaitForSeconds(0.2f);
        }

        if (!teamsInitialized)
        {
            Debug.LogWarning($"{LogPrefix} 팀 배정이 시간 내에 완료되지 않아 기본 로직으로 강제 배정합니다.");
            ForceAssignTeamsFallback();
        }

        UpdateMyTeamSide();
    }

    private void ForceAssignTeamsFallback()
    {
        var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();
        for (int i = 0; i < players.Count; i++)
        {
            TeamSide team = (i % 2 == 0) ? TeamSide.Blue : TeamSide.Red;
            playerTeams[players[i].ActorNumber] = team;
        }

        teamsInitialized = true;
    }

    private void UpdateMyTeamSide()
    {
        if (playerTeams.TryGetValue(PhotonNetwork.LocalPlayer.ActorNumber, out var team))
        {
            myTeamSide = team;
            Debug.Log($"[AllTestScene] 내 팀 확인: {myTeamSide}");
        }
    }

    private bool CheckAllTeamsAssignedInternal()
    {
        if (!PhotonNetwork.InRoom)
        {
            return false;
        }

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            if (!player.CustomProperties.ContainsKey(TeamPropKey))
            {
                return false;
            }

            TeamSide team = (TeamSide)(int)player.CustomProperties[TeamPropKey];
            playerTeams[player.ActorNumber] = team;
        }

        return playerTeams.Count == PhotonNetwork.CurrentRoom.PlayerCount;
    }

    public void AssignTeams()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Debug.Log("[AllTestScene] 클라이언트: 마스터가 아니므로 팀을 배정할 수 없습니다...");
            return;
        }

        var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();

        if (players.Count < 2)
        {
            Debug.LogWarning("[AllTestScene] 플레이어가 2명 미만입니다. 팀 배정을 건너뜁니다.");
            return;
        }

        // 플레이어 인덱스를 셔플해서 랜덤 팀 배정
        List<int> shuffledIndices = Enumerable.Range(0, players.Count).OrderBy(_ => UnityEngine.Random.value).ToList();

        for (int i = 0; i < players.Count; i++)
        {
            TeamSide team = (i % 2 == 0) ? TeamSide.Blue : TeamSide.Red;
            int playerIndex = shuffledIndices[i];

            // [문제 해결] 네트워크를 통해 속성을 설정합니다.
            Hashtable props = new Hashtable
            {
                { TeamPropKey, (int)team }
            };
            players[playerIndex].SetCustomProperties(props);

            // [문제 해결] 마스터 클라이언트 자신의 PlayerTeams 딕셔너리에 즉시 팀 정보를 기록합니다.
            // SetCustomProperties는 자신에게 OnPlayerPropertiesUpdate 콜백을 즉시 발생시키지 않으므로,
            // 수동으로 로컬 데이터를 업데이트하여 타이밍 문제를 해결합니다.
            playerTeams[players[playerIndex].ActorNumber] = team;

            // [추가] 마스터 클라이언트 자신에게도 OnPlayerPropertiesUpdate 콜백을 강제로 호출하여 일관성을 유지합니다.
            if (players[playerIndex].IsLocal)
            {
                OnPlayerPropertiesUpdate(players[playerIndex], props);
            }

            Debug.Log($"[AllTestScene] Actor#{players[playerIndex].ActorNumber} 에게 {team} 팀 배정");
        }
    }

    #endregion

    #region 캐릭터 스폰

    public IEnumerator SpawnAllCharacters()
    {
        // 마스터가 이미 스폰을 수행했는지(룸 프로퍼티로) 확인하여 중복 스폰을 방지
        if (PhotonNetwork.IsMasterClient)
        {
            if (PhotonNetwork.InRoom &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropSpawnedCharacterViews, out var rawExisting) &&
                rawExisting is int[] existing && existing.Length > 0)
            {
                Debug.Log($"{LogPrefix} 스폰이 이미 완료된 것으로 감지되어 중복 스폰을 건너뜁니다. 기존 뷰 수: {existing.Length}");
                // 로컬 목록 동기화를 위해 한 번 채워줌
                TryPopulateFromRoomProperties();
                yield break;
            }
        }

        spawnedCharacters.Clear();
        spawnedCharacterViewIds.Clear();

        if (expectedCharacterCount == 0)
        {
            expectedCharacterCount = playerSelections.Sum(pair => pair.Value.Length);
        }

        if (PhotonNetwork.IsMasterClient)
        {
            SpawnCharactersAsMaster();
        }

        yield return WaitForSpawnCompletion();

        Debug.Log($"{LogPrefix} 총 {spawnedCharacters.Count}개의 캐릭터 스폰 확인 완료");
    }

    private void ShuffleList<T>(List<T> list)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = UnityEngine.Random.Range(0, n + 1); // 0에서 n 사이
            // list[k]와 list[n]의 위치를 서로 교환
            (list[k], list[n]) = (list[n], list[k]);
        }
    }

    private void SpawnCharactersAsMaster()
    {
        ShuffleList(blueTeamSpawnMarkers);
        ShuffleList(redTeamSpawnMarkers);

        foreach (var pair in playerSelections)
        {
            int actorNumber = pair.Key;
            int[] selections = pair.Value;

            TeamSide team = playerTeams.ContainsKey(actorNumber)
              ? playerTeams[actorNumber]
              : TeamSide.Blue;

            for (int i = 0; i < selections.Length; i++)
            {
                string resourcePath = ResolveResourcePath(selections[i]);
                if (string.IsNullOrWhiteSpace(resourcePath))
                {
                    Debug.LogWarning($"{LogPrefix} Actor#{actorNumber} 캐릭터 {selections[i]}의 프리팹 경로를 찾을 수 없습니다.");
                    continue;
                }

                Transform marker = GetNextSpawnMarker(team);
                Vector3 spawnPosition = marker != null ? marker.position : Vector3.zero;

                try
                {
                    // InstantiationData로 팀 정보와 대상 소유자(ActorNumber)를 함께 전달합니다.
                    // 전달 형식: inst[0] = (int)team  (TeamSide enum 값: 0=Blue,1=Red)
                    //            inst[1] = (int)actorNumber (원래 소유자가 누구인지 식별용)
                    GameObject obj = PhotonNetwork.Instantiate(resourcePath, spawnPosition, Quaternion.identity, 0, new object[] { (int)team, actorNumber });
                    RegisterSpawnedCharacter(obj);

                    PhotonView view = obj.GetComponent<PhotonView>();
                    if (view != null)
                    {
                        spawnedCharacterViewIds.Add(view.ViewID);

                        // 소유권 이전은 기존대로 처리합니다.
                        if (actorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
                        {
                            Debug.Log($"{LogPrefix} Actor#{PhotonNetwork.LocalPlayer.ActorNumber}가 Actor#{actorNumber}에게 소유권 이전 시도...");
                            view.TransferOwnership(actorNumber);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"{LogPrefix} 생성된 오브젝트에 PhotonView가 없습니다: {resourcePath}");
                    }

                    Debug.Log($"{LogPrefix} Actor#{actorNumber} 캐릭터 ID {selections[i]} 스폰 완료 (위치: {spawnPosition})");
                }
                catch (Exception e)
                {
                    Debug.LogError($"{LogPrefix} 캐릭터 스폰 중 예외 발생: {e.Message}");
                }
            }
        }

        if (spawnedCharacterViewIds.Count > 0)
        {
            Hashtable props = new Hashtable
            {
                { PropSpawnedCharacterViews, spawnedCharacterViewIds.ToArray() }
            };

            PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        }
    }

    private IEnumerator WaitForSpawnCompletion()
    {
        float elapsed = 0f;

        while (spawnedCharacters.Count < expectedCharacterCount && elapsed < spawnTimeout)
        {
            TryPopulateFromRoomProperties();

            if (spawnedCharacters.Count >= expectedCharacterCount)
            {
                break;
            }

            elapsed += 0.2f;
            yield return new WaitForSeconds(0.2f);
        }

        if (spawnedCharacters.Count < expectedCharacterCount)
        {
            Debug.LogWarning($"{LogPrefix} 예상 스폰 수({expectedCharacterCount})와 실제 스폰 수({spawnedCharacters.Count})가 다릅니다.");
        }
    }

    private void RegisterSpawnedCharacter(GameObject obj)
    {
        if (obj == null || spawnedCharacters.Contains(obj))
        {
            return;
        }

        spawnedCharacters.Add(obj);
    }

    private void TryPopulateFromRoomProperties()
    {
        if (!PhotonNetwork.InRoom)
        {
            return;
        }

        if (!PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropSpawnedCharacterViews, out var raw))
        {
            return;
        }

        int[] viewIds = raw as int[];
        if (viewIds == null || viewIds.Length == 0)
        {
            return;
        }

        foreach (int viewId in viewIds)
        {
            if (viewId <= 0)
            {
                continue;
            }

            if (!spawnedCharacterViewIds.Contains(viewId))
            {
                spawnedCharacterViewIds.Add(viewId);
            }

            PhotonView view = PhotonView.Find(viewId);
            if (view != null && view.gameObject != null && !spawnedCharacters.Contains(view.gameObject))
            {
                spawnedCharacters.Add(view.gameObject);
            }
        }
    }

    private string ResolveResourcePath(int characterId)
    {
        return characterPrefabLookup.TryGetValue(characterId, out var path) ? path : null;
    }

    private Transform GetNextSpawnMarker(TeamSide team)
    {
        List<Transform> list = team == TeamSide.Blue ? blueTeamSpawnMarkers : redTeamSpawnMarkers;
        if (list.Count == 0)
        {
            return null;
        }

        int index = spawnIndices.TryGetValue(team, out var value) ? value : 0;
        Transform marker = list[index % list.Count];
        spawnIndices[team] = index + 1;
        return marker;
    }

    public List<GameObject> GetAllSpawnedCharacters()
    {
        TryPopulateFromRoomProperties();
        return new List<GameObject>(spawnedCharacters.Where(obj => obj != null));
    }

    /// <summary>
    /// 현재 로컬 플레이어가 소유한(IsMine == true) 스폰된 캐릭터들의 GameObject 리스트를 반환합니다.
    /// </summary>
    /// <returns>로컬 플레이어의 캐릭터 리스트</returns>
    public List<GameObject> GetMySpawnedCharacters()
    {
        TryPopulateFromRoomProperties(); // 최신 상태를 반영하기 위해 호출

        List<GameObject> myChars = new List<GameObject>();
        foreach (GameObject character in spawnedCharacters)
        {
            if (character == null) continue;

            PhotonView pv = character.GetComponent<PhotonView>();
            if (pv != null && pv.IsMine)
            {
                myChars.Add(character);
            }
        }
        Debug.Log($"[TeamManager] 로컬 플레이어(Actor#{PhotonNetwork.LocalPlayer.ActorNumber})의 캐릭터 {myChars.Count}개를 찾았습니다. (GetMySpawnedCharacters)");
        return myChars;
    }
    /// <summary>
    /// 로컬 플레이어가 소유한 스폰된 캐릭터 GameObject 리스트를 반환합니다.
    /// </summary>
    public List<GameObject> GetLocalPlayerSpawnedCharacters()
    {
        TryPopulateFromRoomProperties(); // 최신 상태를 반영하기 위해 호출
        List<GameObject> localChars = new List<GameObject>();
        foreach (GameObject character in spawnedCharacters)
        {
            PhotonView pv = character != null ? character.GetComponent<PhotonView>() : null;
            if (pv != null && pv.IsMine)
            {
                localChars.Add(character);
            }
        }
        Debug.Log($"[TeamManager] 로컬 플레이어(Actor#{PhotonNetwork.LocalPlayer.ActorNumber})의 캐릭터 {localChars.Count}개를 찾았습니다.");
        return localChars;
    }

    #endregion

    #region Photon 콜백

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        // AllTestScene 준비 상태 갱신 추적 (디버그)
        if (changedProps.ContainsKey(PropAllTestReady))
        {
            Debug.Log($"[AllTestScene] Actor#{targetPlayer.ActorNumber} 준비 상태 변경: {changedProps[PropAllTestReady]}");
        }

        if (changedProps.ContainsKey(TeamPropKey))
        {
            TeamSide team = (TeamSide)(int)changedProps[TeamPropKey];
            playerTeams[targetPlayer.ActorNumber] = team;

            if (targetPlayer.IsLocal)
            {
                myTeamSide = team;
                Debug.Log($"[AllTestScene] 내 팀 확인: {myTeamSide}");
            }
        }
    }

    /// <summary>
    /// 스폰된 모든 캐릭터의 레이어를 확정된 팀 정보에 따라 설정합니다.
    /// </summary>
    [PunRPC]
    public void SetCharacterLayers()
    {
        // 최신 캐릭터 리스트 확보
        if (spawnedCharacters.Count < expectedCharacterCount)
        {
            TryPopulateFromRoomProperties();
        }

        Debug.Log($"{LogPrefix} 모든 캐릭터의 레이어를 팀에 맞게 설정합니다.");

        foreach (var character in spawnedCharacters)
        {
            if (character == null) continue;

            var view = character.GetComponent<PhotonView>();
            if (view == null) continue;

            int layer = -1;

            // 1) InstantiationData가 있으면 우선 사용 (inst[0] = team (TeamSide enum: 0=Blue,1=Red) 또는 string layerName)
            object[] inst = view.InstantiationData;
            if (inst != null && inst.Length > 0)
            {
                try
                {
                    if (inst[0] is int instTeam)
                    {
                        // TeamSide enum convention 사용: 0 = Blue, 1 = Red
                        string layerNameFromInst = (instTeam == (int)TeamSide.Blue) ? "BlueTeam" : "RedTeam";
                        layer = LayerMask.NameToLayer(layerNameFromInst);
                    }
                    else if (inst[0] is string instLayerName)
                    {
                        layer = LayerMask.NameToLayer(instLayerName);
                    }
                }
                catch
                {
                    // 무시하고 fallback 사용
                    layer = -1;
                }
            }

            // 2) InstData가 없거나 무효면 기존 로직(Owner 기반)을 사용
            if (layer < 0)
            {
                if (view.Owner == null)
                {
                    Debug.LogWarning($"{LogPrefix} 캐릭터 '{character.name}'의 Owner가 null입니다. 레이어 설정을 건너뜁니다.");
                    continue;
                }

                if (PlayerTeams.TryGetValue(view.Owner.ActorNumber, out TeamSide teamSide))
                {
                    string layerName = (teamSide == TeamSide.Blue) ? "BlueTeam" : "RedTeam";
                    layer = LayerMask.NameToLayer(layerName);
                }
                else
                {
                    Debug.LogWarning($"{LogPrefix} 캐릭터 '{character.name}'의 소유자(Actor#{view.Owner.ActorNumber}) 팀 정보를 찾을 수 없습니다.");
                    continue;
                }
            }

            if (layer == -1)
            {
                Debug.LogError($"{LogPrefix} 유효하지 않은 레이어 인덱스입니다. 오브젝트: {character.name}");
                continue;
            }

            SetLayerRecursively(character, layer);
            Debug.Log($"{LogPrefix} 캐릭터 '{character.name}' (뷰ID: {view.ViewID})의 레이어를 인덱스 {layer}로 설정했습니다.");
        }
    }

    /// <summary>
    /// [추가] 마스터 클라이언트가 모든 클라이언트에게 레이어 설정을 요청하는 RPC 호출입니다.
    /// </summary>
    public void RequestSetAllCharacterLayers()
    {
        if (!PhotonNetwork.IsMasterClient) return;
        photonView.RPC(nameof(SetCharacterLayers), RpcTarget.All);
    }

    /// <summary>
    /// 지정된 게임오브젝트와 모든 자식 오브젝트의 레이어를 재귀적으로 변경합니다.
    /// </summary>
    /// <param name="obj">레이어를 변경할 부모 게임오브젝트</param>
    /// <param name="newLayer">새로운 레이어</param>
    private void SetLayerRecursively(GameObject obj, int newLayer)
    {
        if (obj == null) return;

        obj.layer = newLayer;

        foreach (Transform child in obj.transform)
        {
            if (child == null) continue;
            SetLayerRecursively(child.gameObject, newLayer);
        }
    }

    #endregion

    #region 맵 시드 적용

    private void ApplySeedToGenerator()
    {
        if (!PhotonNetwork.InRoom)
        {
            return;
        }

        if (!PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PropMapSeed))
        {
            return;
        }

        int seed = (int)PhotonNetwork.CurrentRoom.CustomProperties[PropMapSeed];

        var generator = FindFirstObjectByType<TilemapHillsGenerator>();
        if (generator != null)
        {
            generator.randomizeSeed = false;
            generator.seed = seed;
            Debug.Log($"{LogPrefix} TilemapHillsGenerator에 맵 시드 적용: {seed}");
        }
    }

    #endregion

    #region AllTestScene Orchestration

    // AllTestScene 전체 플로우:
    // 1) 맵 준비 대기 -> 로컬 준비 플래그 on
    // 2) 최소 10초 연출 + 전원 준비 배리어
    // 3) 팀/스폰(마스터) -> 스폰 완료 대기
    // 4) 전투 시작(마스터)
    private IEnumerator RunAllTestSceneFlow()
    {
        // 1) 맵 준비(시드/마커) 대기
        yield return WaitForMapReady();

        // 로컬 준비 신호 (로딩 UI/연출은 외부에서 수행할 수 있음)
        SetAllTestReady(true);

        // 2) 최소 연출 10초 보장 + 전원 준비 배리어
        yield return WaitForMinPresentationAndAllReady(10f);

        // 3) 팀/스폰(마스터), 스폰 결과 동기화 대기
        yield return EnsureTeamsAssigned();
        FindSpawnMarkers();
        yield return SpawnAllCharacters();

        // 4) 전투 시작(마스터만)
        if (PhotonNetwork.IsMasterClient)
        {
            try
            {
                var tm = FindFirstObjectByType<TurnManager>();
                if (tm != null)
                {
                    tm.StartBattle(GetAllSpawnedCharacters());
                }
                else
                {
                    Debug.LogWarning($"{LogPrefix} TurnManager를 찾을 수 없습니다. 전투 시작을 진행할 수 없습니다.");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"{LogPrefix} StartBattle 중 예외: {e.Message}");
            }
        }
    }

    #endregion
}
