using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
 /// ĳ���� ���� ���� �ε�, �� ����, �������� ����ϴ� �Ŵ����Դϴ�.
/// </summary>
public class TeamManager : MonoBehaviourPunCallbacks
{
    private const string LogPrefix = "[CharacterManager]";
    private const string PropCharSelection = "CS";
    private const string PropMapSeed = "MapSeed";
    private const string TeamPropKey = "TeamSide";
    private const float MapSeedWaitDuration = 1.0f;
    private const string PropSpawnedCharacterViews = "SpawnedCharacterViews";
	// AllTestScene 전용: 플레이어별 준비 배리어
	private const string PropAllTestReady = "RdyAllTest";

    [Serializable]
    public class CharacterPrefabEntry
    {
        [Tooltip("ĳ���� ���� ������ ���޵Ǵ� ID ��")]
        public int characterId;

        [Tooltip("Resources ���� ��� (��: Characters/Warrior)")]
        public string resourcePath;
    }

    public enum TeamSide
    {
        Blue = 0,
        Red = 1
    }

    [Header("ĳ���� ������ ����")]
    [Tooltip("ĳ���� ���� ID�� Resources ��� ����")]
    [SerializeField] private List<CharacterPrefabEntry> characterPrefabs = new();

    [Header("���� ��Ŀ ����")]
    [Tooltip("������(����) ���� ��Ŀ �θ�")]
    public Transform leftSpawnMarkerRoot;

    [Tooltip("������(������) ���� ��Ŀ �θ�")]
    public Transform rightSpawnMarkerRoot;

    [Tooltip("�ڵ� Ž�� �� ����� ���� ��Ŀ �̸�")]
    public string leftSpawnMarkerName = "LeftSpawn";

    [Tooltip("�ڵ� Ž�� �� ����� ������ ��Ŀ �̸�")]
    public string rightSpawnMarkerName = "RightSpawn";

    [Header("���� ��� ����")]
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
                Debug.LogWarning($"{LogPrefix} �ߺ��� ĳ���� ID�� �����Ǿ����ϴ�: {entry.characterId}");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.resourcePath))
            {
                Debug.LogWarning($"{LogPrefix} ĳ���� ID {entry.characterId}�� ���� Resources ��ΰ� ��� �ֽ��ϴ�.");
                continue;
            }

            characterPrefabLookup.Add(entry.characterId, entry.resourcePath);
        }
    }

    #region ���� ���� �ε�

    public void LoadAndDisplayPlayerSelections()
    {
        playerSelections.Clear();
        expectedCharacterCount = 0;

        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning($"{LogPrefix} Photon �뿡 �������� ���� �����Դϴ�.");
            return;
        }

        Debug.Log("========== [AllTestScene] �� ��ȯ - ĳ���� ���� ���� Ȯ�� ==========");
        Debug.Log($"[AllTestScene] ���� ��: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
        Debug.Log($"[AllTestScene] �� �÷��̾� ��: {PhotonNetwork.CurrentRoom.PlayerCount}");

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PropCharSelection + player.ActorNumber;

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out var value) && value is int[] selection)
            {
                playerSelections[player.ActorNumber] = selection;
                expectedCharacterCount += selection.Length;

                if (player.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    Debug.Log($"[AllTestScene] �� ĳ���� ���� ���� (Actor#{player.ActorNumber}): [{string.Join(", ", selection)}]");
                }
                else
                {
                    Debug.Log($"[AllTestScene] ��� ĳ���� ���� ���� (Actor#{player.ActorNumber}): [{string.Join(", ", selection)}]");
                }
            }
            else
            {
                Debug.LogError($"[AllTestScene] Actor#{player.ActorNumber} ���� ���� ����!");
            }
        }

        Debug.Log($"========== �� {playerSelections.Count}���� �÷��̾� ���� �ε� �Ϸ� ==========");

        if (playerSelections.TryGetValue(PhotonNetwork.LocalPlayer.ActorNumber, out var mySelection) && mySelection.Length > 0)
        {
            Debug.Log($"[AllTestScene] ���� {mySelection.Length}���� ĳ���͸� �����߽��ϴ�.");
        }
        else
        {
            Debug.LogWarning("[AllTestScene] �� ĳ���� ������ �����ϴ�. Inspector���� �⺻ �������� Ȯ���ϼ���.");
        }
    }

    public int[] GetCharactersForPlayer(int actorNumber)
    {
        return actorNumber != -1 && playerSelections.TryGetValue(actorNumber, out var value)
            ? value
            : Array.Empty<int>();
    }

    #endregion

    #region ��/���� �غ�

    public IEnumerator WaitForMapReady()
    {
        // �õ尡 �� ������Ƽ�� ������ �ð� ���
        float timer = 0f;
        while (timer < MapSeedWaitDuration && PhotonNetwork.InRoom && !PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PropMapSeed))
        {
            timer += 0.1f;
            yield return new WaitForSeconds(0.1f);
        }

        ApplySeedToGenerator();

        // Markers ������Ʈ�� ������ ������ ���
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
        Debug.Log("[AllTestScene] ========== ���� ��Ŀ ã�� ==========");

        blueTeamSpawnMarkers.Clear();
        redTeamSpawnMarkers.Clear();

        // ��� 1: Inspector���� ������ ��Ʈ ���
        if (leftSpawnMarkerRoot != null)
        {
            foreach (Transform child in leftSpawnMarkerRoot)
            {
                blueTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] ������(����) ���� ��Ŀ �߰�: {child.name} ��ġ: {child.position}");
            }
        }

        if (rightSpawnMarkerRoot != null)
        {
            foreach (Transform child in rightSpawnMarkerRoot)
            {
                redTeamSpawnMarkers.Add(child);
                Debug.Log($"[AllTestScene] ������(������) ���� ��Ŀ �߰�: {child.name} ��ġ: {child.position}");
            }
        }

        // ��� 2: �̸� ��� �ڵ� �˻�
        if (blueTeamSpawnMarkers.Count == 0)
        {
            GameObject leftMarker = GameObject.Find(leftSpawnMarkerName);
            if (leftMarker != null)
            {
                blueTeamSpawnMarkers.Add(leftMarker.transform);
                Debug.Log($"[AllTestScene] �ڵ� �߰�: ������(����) ���� ��Ŀ '{leftSpawnMarkerName}' ��ġ: {leftMarker.transform.position}");
            }
        }

        if (redTeamSpawnMarkers.Count == 0)
        {
            GameObject rightMarker = GameObject.Find(rightSpawnMarkerName);
            if (rightMarker != null)
            {
                redTeamSpawnMarkers.Add(rightMarker.transform);
                Debug.Log($"[AllTestScene] �ڵ� �߰�: ������(������) ���� ��Ŀ '{rightSpawnMarkerName}' ��ġ: {rightMarker.transform.position}");
            }
        }

        // ��� 3: Markers ��ü ���� �˻�
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            GameObject markersRoot = GameObject.Find("Markers");
            if (markersRoot != null)
            {
                Debug.Log("[AllTestScene] 'Markers' GameObject �߰�, �ڽ� �˻� ��...");

                foreach (Transform child in markersRoot.transform)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers���� �߰�: ������(����) ���� ��Ŀ '{child.name}' ��ġ: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Markers���� �߰�: ������(������) ���� ��Ŀ '{child.name}' ��ġ: {child.position}");
                    }
                }
            }
        }

        // ��� 4: Tilemap �����⿡�� �˻�
        if (blueTeamSpawnMarkers.Count == 0 || redTeamSpawnMarkers.Count == 0)
        {
            TilemapHillsGenerator generator = FindObjectOfType<TilemapHillsGenerator>();
            if (generator != null && generator.spawnMarkersRoot != null)
            {
                Debug.Log("[AllTestScene] TilemapHillsGenerator�� spawnMarkersRoot���� �˻� ��...");

                foreach (Transform child in generator.spawnMarkersRoot)
                {
                    if (child.name.Contains("Left") || child.name.Contains(leftSpawnMarkerName))
                    {
                        blueTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator���� �߰�: ������(����) ���� ��Ŀ '{child.name}' ��ġ: {child.position}");
                    }
                    else if (child.name.Contains("Right") || child.name.Contains(rightSpawnMarkerName))
                    {
                        redTeamSpawnMarkers.Add(child);
                        Debug.Log($"[AllTestScene] Generator���� �߰�: ������(������) ���� ��Ŀ '{child.name}' ��ġ: {child.position}");
                    }
                }
            }
        }

        if (blueTeamSpawnMarkers.Count == 0 && redTeamSpawnMarkers.Count == 0)
        {
            Debug.LogWarning("[AllTestScene] ���� ��Ŀ�� ã�� �� �����ϴ�! �� ���� �ý����� Ȯ���ϼ���.");
        }
        else
        {
            Debug.Log($"[AllTestScene] ���� ��Ŀ ã�� �Ϸ� - ������: {blueTeamSpawnMarkers.Count}��, ������: {redTeamSpawnMarkers.Count}��");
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
            Debug.LogWarning($"{LogPrefix} �� ������ �ð� ���� �Ϸ���� �ʾ� �⺻ �������� �����մϴ�.");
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
            Debug.Log($"[AllTestScene] �� �� Ȯ��: {myTeamSide}");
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
            Debug.Log("[AllTestScene] Ŭ���̾�Ʈ: �������� �� ������ ��� ��...");
            return;
        }

        var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();

        if (players.Count < 2)
        {
            Debug.LogWarning("[AllTestScene] �÷��̾ 2�� �̸��Դϴ�. �� ������ �ǳʶݴϴ�.");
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

            Debug.Log($"[AllTestScene] Actor#{players[playerIndex].ActorNumber} �� {team} �� ����");
        }
    }

    #endregion

    #region ĳ���� ����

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

        Debug.Log($"{LogPrefix} �� {spawnedCharacters.Count}���� ĳ���� ���� Ȯ�� �Ϸ�");
    }

    private void ShuffleList<T>(List<T> list)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = UnityEngine.Random.Range(0, n + 1); // 0���� n����
            // list[k]�� list[n]�� ��ġ�� �ٲ�
            (list[k], list[n]) = (list[n], list[k]);
        }
    }

    private void SpawnCharactersAsMaster()
    {
        ShuffleList(blueTeamSpawnMarkers);
        ShuffleList(redTeamSpawnMarkers);

        foreach (var pair in playerSelections)
        {
            int actorNumber = pair.Key; // Blue�� = 1, Red�� = 2
            int[] selections = pair.Value;

            TeamSide team = playerTeams.ContainsKey(actorNumber)
              ? playerTeams[actorNumber]
              : TeamSide.Blue;

            for (int i = 0; i < selections.Length; i++)
            {
                string resourcePath = ResolveResourcePath(selections[i]);
                if (string.IsNullOrWhiteSpace(resourcePath))
                {
                    Debug.LogWarning($"{LogPrefix} Actor#{actorNumber} ĳ���� {selections[i]}�� ���� ������ ��θ� ã�� �� �����ϴ�.");
                    continue;
                }

                Transform marker = GetNextSpawnMarker(team);
                Vector3 spawnPosition = marker != null ? marker.position : Vector3.zero;

                try
                {
                    // 1. ������ Ŭ���̾�Ʈ(Actor 1)�� �������� �켱 ����
                    GameObject obj = PhotonNetwork.Instantiate(resourcePath, spawnPosition, Quaternion.identity);
                    RegisterSpawnedCharacter(obj);

                    PhotonView view = obj.GetComponent<PhotonView>();
                    if (view != null)
                    {
                        spawnedCharacterViewIds.Add(view.ViewID);

                        // 2. 
                        // ���� �� ĳ������ ���� ������ ������ Ŭ���̾�Ʈ(�ڽ�)�� �ƴ϶��,
                        // �ش� �÷��̾�(actorNumber)���� �������� ����
                        if (actorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
                        {
                            Debug.Log($"{LogPrefix} Actor#{PhotonNetwork.LocalPlayer.ActorNumber}�� Actor#{actorNumber}���� ������ ���� �õ�...");
                            view.TransferOwnership(actorNumber);
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"{LogPrefix} ������ ��ü�� PhotonView�� �����ϴ�: {resourcePath}");
                    }

                    Debug.Log($"{LogPrefix} Actor#{actorNumber} ĳ���� ID {selections[i]} ���� �Ϸ� (��ġ: {spawnPosition})");
                }
                catch (Exception e)
                {
                    Debug.LogError($"{LogPrefix} ĳ���� ���� �� ���� �߻�: {e.Message}");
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
            Debug.LogWarning($"{LogPrefix} ���� ���� ��({expectedCharacterCount})�� ���� ���� ��({spawnedCharacters.Count})�� �ٸ��ϴ�.");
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
                Debug.Log($"[AllTestScene] �� �� Ȯ��: {myTeamSide}");
            }
        }
    }

    #endregion

    #region �� �õ� ����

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
            Debug.Log($"{LogPrefix} TilemapHillsGenerator�� �õ� ����: {seed}");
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
				var tm = FindObjectOfType<TurnManager>();
				if (tm != null)
				{
					tm.StartBattle(GetAllSpawnedCharacters());
				}
				else
				{
					Debug.LogWarning($"{LogPrefix} TurnManager�� ã�� �� �����ϴ�. ���� ���佺�� ���� ����.");
				}
			}
			catch (Exception e)
			{
				Debug.LogError($"{LogPrefix} StartBattle �߿� ����: {e.Message}");
			}
		}
	}
	
	#endregion
}

