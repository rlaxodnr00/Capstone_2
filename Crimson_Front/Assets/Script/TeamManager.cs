using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// 캐릭터 선택 정보 로드, 팀 배정, 스폰까지 담당하는 매니저입니다.
/// </summary>
public class TeamManager : MonoBehaviourPunCallbacks
{
    private const string LogPrefix = "[CharacterManager]";
    private const string PropCharSelection = "CS";
    private const string PropMapSeed = "MapSeed";
    private const string TeamPropKey = "TeamSide";
    private const float MapSeedWaitDuration = 1.0f;
    private const string PropSpawnedCharacterViews = "SpawnedCharacterViews";

    [Serializable]
    public class CharacterPrefabEntry
    {
        [Tooltip("캐릭터 선택 씬에서 전달되는 ID 값")]
        public int characterId;

        [Tooltip("Resources 기준 경로 (예: Characters/Warrior)")]
        public string resourcePath;
    }

    public enum TeamSide
    {
        Blue = 0,
        Red = 1
    }

    [Header("캐릭터 프리팹 설정")]
    [Tooltip("캐릭터 선택 ID와 Resources 경로 매핑")]
    [SerializeField] private List<CharacterPrefabEntry> characterPrefabs = new();

    [Header("스폰 마커 설정")]
    [Tooltip("블루팀(왼쪽) 스폰 마커 부모")]
    public Transform leftSpawnMarkerRoot;

    [Tooltip("레드팀(오른쪽) 스폰 마커 부모")]
    public Transform rightSpawnMarkerRoot;

    [Tooltip("자동 탐색 시 사용할 왼쪽 마커 이름")]
    public string leftSpawnMarkerName = "LeftSpawn";

    [Tooltip("자동 탐색 시 사용할 오른쪽 마커 이름")]
    public string rightSpawnMarkerName = "RightSpawn";

    [Header("스폰 대기 설정")]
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
                Debug.LogWarning($"{LogPrefix} 캐릭터 ID {entry.characterId}에 대한 Resources 경로가 비어 있습니다.");
                continue;
            }

            characterPrefabLookup.Add(entry.characterId, entry.resourcePath);
        }
    }

    #region 선택 정보 로드

    public void LoadAndDisplayPlayerSelections()
    {
        playerSelections.Clear();
        expectedCharacterCount = 0;

        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning($"{LogPrefix} Photon 룸에 입장하지 않은 상태입니다.");
            return;
        }

        Debug.Log("========== [AllTestScene] 씬 전환 - 캐릭터 선택 정보 확인 ==========");
        Debug.Log($"[AllTestScene] 현재 씬: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
        Debug.Log($"[AllTestScene] 총 플레이어 수: {PhotonNetwork.CurrentRoom.PlayerCount}");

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
                Debug.LogError($"[AllTestScene] Actor#{player.ActorNumber} 선택 정보 없음!");
            }
        }

        Debug.Log($"========== 총 {playerSelections.Count}명의 플레이어 정보 로드 완료 ==========");

        if (playerSelections.TryGetValue(PhotonNetwork.LocalPlayer.ActorNumber, out var mySelection) && mySelection.Length > 0)
        {
            Debug.Log($"[AllTestScene] 나는 {mySelection.Length}개의 캐릭터를 선택했습니다.");
        }
        else
        {
            Debug.LogWarning("[AllTestScene] 내 캐릭터 정보가 없습니다. Inspector에서 기본 프리팹을 확인하세요.");
        }
    }

    public int[] GetCharactersForPlayer(int actorNumber)
    {
        return actorNumber != -1 && playerSelections.TryGetValue(actorNumber, out var value)
            ? value
            : Array.Empty<int>();
    }

    #endregion

    #region 맵/스폰 준비

    public IEnumerator WaitForMapReady()
    {
        // 시드가 룸 프로퍼티에 공유될 시간 대기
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

    public void FindSpawnMarkers()
    {
        Debug.Log("[AllTestScene] ========== 스폰 마커 찾기 ==========");

        blueTeamSpawnMarkers.Clear();
        redTeamSpawnMarkers.Clear();

        // 방법 1: Inspector에서 지정된 루트 사용
        if (leftSpawnMarkerRoot != null)
        {
            foreach (Transform child in leftSpawnMarkerRoot)
            {
                blueTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] 블루팀(왼쪽) 스폰 마커 발견: {child.name} 위치: {child.position}");
            }
        }

        if (rightSpawnMarkerRoot != null)
        {
            foreach (Transform child in rightSpawnMarkerRoot)
            {
                redTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] 레드팀(오른쪽) 스폰 마커 발견: {child.name} 위치: {child.position}");
            }
        }

        // 방법 2: 이름 기반 자동 검색
        if (blueTeamSpawnMarkers.Count == 0)
        {
            GameObject leftMarker = GameObject.Find(leftSpawnMarkerName);
            if (leftMarker != null)
            {
                blueTeamSpawnMarkers.Add(leftMarker.transform);
                Debug.Log($"[AllTestScene] 자동 발견: 블루팀(왼쪽) 스폰 마커 '{leftSpawnMarkerName}' 위치: {leftMarker.transform.position}");
            }
        }

        if (redTeamSpawnMarkers.Count == 0)
        {
            GameObject rightMarker = GameObject.Find(rightSpawnMarkerName);
            if (rightMarker != null)
            {
                redTeamSpawnMarkers.Add(rightMarker.transform);
                Debug.Log($"[AllTestScene] 자동 발견: 레드팀(오른쪽) 스폰 마커 '{rightSpawnMarkerName}' 위치: {rightMarker.transform.position}");
            }
        }

        // 방법 3: Markers 객체 하위 검색
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            GameObject markersRoot = GameObject.Find("Markers");
            if (markersRoot != null)
            {
                Debug.Log("[AllTestScene] 'Markers' GameObject 발견, 자식 검색 중...");

                foreach (Transform child in markersRoot.transform)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers에서 발견: 블루팀(왼쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers에서 발견: 레드팀(오른쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                }
            }
        }

        // 방법 4: Tilemap 생성기에서 검색
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            TilemapHillsGenerator generator = FindObjectOfType<TilemapHillsGenerator>();
            if (generator != null && generator.spawnMarkersRoot != null)
            {
                Debug.Log("[AllTestScene] TilemapHillsGenerator의 spawnMarkersRoot에서 검색 중...");

                foreach (Transform child in generator.spawnMarkersRoot)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator에서 발견: 블루팀(왼쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator에서 발견: 레드팀(오른쪽) 스폰 마커 '{child.name}' 위치: {child.position}");
                    }
                }
            }
        }

        if (blueTeamSpawnMarkers.Count == 0 && redTeamSpawnMarkers.Count == 0)
        {
            Debug.LogWarning("[AllTestScene] 스폰 마커를 찾을 수 없습니다! 맵 생성 시스템을 확인하세요.");
        }
        else
        {
            Debug.Log($"[AllTestScene] 스폰 마커 찾기 완료 - 블루팀: {blueTeamSpawnMarkers.Count}개, 레드팀: {redTeamSpawnMarkers.Count}개");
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
            Debug.LogWarning($"{LogPrefix} 팀 배정이 시간 내에 완료되지 않아 기본 로직으로 진행합니다.");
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
            Debug.Log($"[AllTestScene] 내 팀 확정: {myTeamSide}");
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
            Debug.Log("[AllTestScene] 클라이언트: 마스터의 팀 배정을 대기 중...");
            return;
        }

        var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();

        if (players.Count < 2)
        {
            Debug.LogWarning("[AllTestScene] 플레이어가 2명 미만입니다. 팀 배정을 건너뜁니다.");
            return;
        }

        List<int> shuffledIndices = Enumerable.Range(0, players.Count).OrderBy(_ => UnityEngine.Random.value).ToList();

        for (int i = 0; i < players.Count; i++)
        {
            TeamSide team = (i % 2 == 0) ? TeamSide.Blue : TeamSide.Red;
            int playerIndex = shuffledIndices[i];

            Hashtable props = new Hashtable
            {
                { TeamPropKey, (int)team }
            };

            players[playerIndex].SetCustomProperties(props);
            playerTeams[players[playerIndex].ActorNumber] = team;

            Debug.Log($"[AllTestScene] Actor#{players[playerIndex].ActorNumber} → {team} 팀 배정");
        }
    }

    #endregion

    #region 캐릭터 스폰

    public IEnumerator SpawnAllCharacters()
    {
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

    private void SpawnCharactersAsMaster()
    {
        foreach (var pair in playerSelections)
        {
            int actorNumber = pair.Key; // Blue팀 = 1, Red팀 = 2
            int[] selections = pair.Value;

            TeamSide team = playerTeams.ContainsKey(actorNumber)
              ? playerTeams[actorNumber]
              : TeamSide.Blue;

            for (int i = 0; i < selections.Length; i++)
            {
                string resourcePath = ResolveResourcePath(selections[i]);
                if (string.IsNullOrWhiteSpace(resourcePath))
                {
                    Debug.LogWarning($"{LogPrefix} Actor#{actorNumber} 캐릭터 {selections[i]}에 대한 프리팹 경로를 찾을 수 없습니다.");
                    continue;
                }

                Transform marker = GetNextSpawnMarker(team);
                Vector3 spawnPosition = marker != null ? marker.position : Vector3.zero;

                try
                {
                    // 1. 마스터 클라이언트(Actor 1)의 권한으로 우선 생성
                    GameObject obj = PhotonNetwork.Instantiate(resourcePath, spawnPosition, Quaternion.identity);
                    RegisterSpawnedCharacter(obj);

                    PhotonView view = obj.GetComponent<PhotonView>();
                    if (view != null)
                    {
                        spawnedCharacterViewIds.Add(view.ViewID);

                        // 2. 
                        // 만약 이 캐릭터의 원래 주인이 마스터 클라이언트(자신)가 아니라면,
                        // 해당 플레이어(actorNumber)에게 소유권을 이전
                        if (actorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
                        {
                            Debug.Log($"{LogPrefix} Actor#{PhotonNetwork.LocalPlayer.ActorNumber}가 Actor#{actorNumber}에게 소유권 이전 시도...");
                            view.TransferOwnership(actorNumber);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"{LogPrefix} 스폰된 객체에 PhotonView가 없습니다: {resourcePath}");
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

    #endregion

    #region Photon Callbacks

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (changedProps.ContainsKey(TeamPropKey))
        {
            TeamSide team = (TeamSide)(int)changedProps[TeamPropKey];
            playerTeams[targetPlayer.ActorNumber] = team;

            if (targetPlayer.IsLocal)
            {
                myTeamSide = team;
                Debug.Log($"[AllTestScene] 내 팀 확정: {myTeamSide}");
            }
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

        var generator = FindObjectOfType<TilemapHillsGenerator>();
        if (generator != null)
        {
            generator.randomizeSeed = false;
            generator.seed = seed;
            Debug.Log($"{LogPrefix} TilemapHillsGenerator에 시드 적용: {seed}");
        }
    }

    #endregion
}

