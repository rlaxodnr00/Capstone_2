using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using System.Linq;
using System;

// 드래그 앤 드롭 방식의 캐릭터 배치 매니저
public class InGamePlacementManager_DragDrop : MonoBehaviourPunCallbacks
{
    // === 상수 키 정의 ===
    private const string PROP_CHAR_SELECTION = "CS";
    private const string PROP_TEAM_SIDE = "TeamSide";
    private const string PROP_PLACEMENT = "Placement";

    // === 진영 정의 ===
    public enum TeamSide
    {
        Left = 0,
        Right = 1
    }

    [Header("References")]
    public InGameManager gameManager;
    public Canvas placementCanvas; // 드래그용 Canvas

    [Header("Placement Settings")]
    public float placementTimeLimit = 15.0f;
    private float currentTime = 0f;
    public const int PLACEMENT_SLOTS = 5;

    [Header("Prefabs")]
    public GameObject characterPrefab; // 캐릭터 UI 프리팹 (DraggableCharacter 컴포넌트 포함)

    [Header("Slots")]
    public PlacementSlot[] placementSlots = new PlacementSlot[PLACEMENT_SLOTS]; // 배치 슬롯 (5개)

    [Header("Placement Positions (3D World)")]
    public Transform[] leftPlacementPositions = new Transform[PLACEMENT_SLOTS];
    public Transform[] rightPlacementPositions = new Transform[PLACEMENT_SLOTS];

    [Header("Camera Settings")]
    public Transform leftCameraPosition;
    public Transform rightCameraPosition;
    public Camera mainCamera;

    [Header("UI")]
    public UnityEngine.UI.Button confirmButton; // 확정 버튼
    public TMPro.TMP_Text timerText;
    public TMPro.TMP_Text teamSideText;

    // === 진영 정보 ===
    private Dictionary<int, TeamSide> playerTeams = new Dictionary<int, TeamSide>();
    private TeamSide myTeamSide;

    // === 선택 정보 ===
    private Dictionary<int, int[]> playerSelections = new Dictionary<int, int[]>();
    private int[] myCharacters; // 내가 선택한 캐릭터 ID 배열

    // === 배치 상태 ===
    private List<DraggableCharacter> spawnedCharacters = new List<DraggableCharacter>();
    private DraggableCharacter currentDraggingCharacter = null;
    private bool isPlacementConfirmed = false;

    // === 이벤트 ===
    public event Action<float> OnTimerUpdate;
    public event Action OnPlacementCompleted;

    void Update()
    {
        if (!isPlacementConfirmed)
        {
            currentTime -= Time.deltaTime;
            OnTimerUpdate?.Invoke(currentTime);

            // 타이머 UI 업데이트
            if (timerText != null)
            {
                int displayTime = Mathf.CeilToInt(currentTime);
                timerText.text = $"Time: {displayTime}s";
                timerText.color = (displayTime <= 5) ? Color.red : Color.white;
            }

            // 시간 초과 시 자동 확정
            if (currentTime <= 0f)
            {
                currentTime = 0f;
                Debug.Log($"[Placement] 시간 초과! 현재 위치로 확정");
                CompletePlacement();
            }
        }

        // 드래그 중 가장 가까운 슬롯 찾기
        if (currentDraggingCharacter != null)
        {
            UpdateNearestSlotHighlight();
        }
    }

    // ===================================
    // 배치 페이즈 시작
    // ===================================
    public void StartPlacementPhase()
    {
        Debug.Log($"[Placement] 배치 페이즈 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");

        // 1. 선택 정보 로드
        LoadPlayerSelections();

        // 2. 진영 할당
        AssignTeamSides();

        // 3. 카메라 설정
        SetupCameraForTeam();

        // 4. 슬롯 인덱스 설정
        SetupSlots();

        // 5. 캐릭터 UI 생성 및 랜덤 배치
        SpawnCharacterUIAndRandomPlace();

        // 6. 확정 버튼 설정 (처음부터 활성화)
        SetupConfirmButton();

        // 7. 타이머 시작
        currentTime = placementTimeLimit;
        Debug.Log($"[Placement] 배치 제한 시간: {placementTimeLimit}초");
    }

    // 선택 정보 로드
    private void LoadPlayerSelections()
    {
        Debug.Log("[Placement] ========== 캐릭터 선택 정보 로드 ==========");

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_CHAR_SELECTION + player.ActorNumber;

            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key))
            {
                int[] selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];
                playerSelections[player.ActorNumber] = selection;

                if (player.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    myCharacters = selection;
                    Debug.Log($"[Placement] 내 캐릭터: [{string.Join(", ", myCharacters)}]");
                }
            }
        }
    }

    // 진영 할당
    private void AssignTeamSides()
    {
        if (PhotonNetwork.IsMasterClient)
        {
            bool alreadyAssigned = PhotonNetwork.CurrentRoom.Players.Values
                .All(p => p.CustomProperties.ContainsKey(PROP_TEAM_SIDE));

            if (!alreadyAssigned)
            {
                var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();
                for (int i = 0; i < players.Count; i++)
                {
                    TeamSide side = (i == 0) ? TeamSide.Left : TeamSide.Right;
                    Hashtable props = new Hashtable { { PROP_TEAM_SIDE, (int)side } };
                    players[i].SetCustomProperties(props);
                    playerTeams[players[i].ActorNumber] = side;
                    Debug.Log($"[MasterClient] Actor#{players[i].ActorNumber} → {side} 진영");
                }
            }
        }

        if (PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(PROP_TEAM_SIDE))
        {
            myTeamSide = (TeamSide)(int)PhotonNetwork.LocalPlayer.CustomProperties[PROP_TEAM_SIDE];
            Debug.Log($"[Placement] 내 진영: {myTeamSide}");

            if (teamSideText != null)
            {
                string sideText = (myTeamSide == TeamSide.Left) ? "LEFT" : "RIGHT";
                teamSideText.text = $"Team: {sideText}";
                teamSideText.color = (myTeamSide == TeamSide.Left) ? Color.blue : Color.red;
            }
        }
    }

    // 카메라 설정
    private void SetupCameraForTeam()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("[Placement] 메인 카메라를 찾을 수 없습니다!");
            return;
        }

        Transform targetCameraTransform = (myTeamSide == TeamSide.Left) ? leftCameraPosition : rightCameraPosition;

        if (targetCameraTransform != null)
        {
            mainCamera.transform.position = targetCameraTransform.position;
            mainCamera.transform.rotation = targetCameraTransform.rotation;
            Debug.Log($"[Placement] 카메라 설정 완료: {myTeamSide} 진영");
        }
        else
        {
            Vector3 defaultPos = (myTeamSide == TeamSide.Left) ? new Vector3(-10f, 5f, 0f) : new Vector3(10f, 5f, 0f);
            Quaternion defaultRot = (myTeamSide == TeamSide.Left) ? Quaternion.Euler(30f, 90f, 0f) : Quaternion.Euler(30f, -90f, 0f);
            mainCamera.transform.position = defaultPos;
            mainCamera.transform.rotation = defaultRot;
            Debug.LogWarning($"[Placement] 카메라 Transform 미할당, 기본 위치 사용");
        }
    }

    // 슬롯 인덱스 설정
    private void SetupSlots()
    {
        for (int i = 0; i < placementSlots.Length; i++)
        {
            if (placementSlots[i] != null)
            {
                placementSlots[i].slotIndex = i;
            }
        }
    }

    // 캐릭터 UI 생성 및 랜덤 배치
    private void SpawnCharacterUIAndRandomPlace()
    {
        if (myCharacters == null || myCharacters.Length == 0)
        {
            Debug.LogError("[Placement] 선택된 캐릭터가 없습니다!");
            return;
        }

        // 랜덤하게 2개 슬롯 선택
        List<int> availableSlots = Enumerable.Range(0, PLACEMENT_SLOTS).ToList();
        List<int> selectedSlots = new List<int>();

        for (int i = 0; i < myCharacters.Length; i++)
        {
            int randomIndex = UnityEngine.Random.Range(0, availableSlots.Count);
            int slotIndex = availableSlots[randomIndex];
            selectedSlots.Add(slotIndex);
            availableSlots.RemoveAt(randomIndex);
        }

        Debug.Log($"[Placement] 랜덤 배치 슬롯: [{string.Join(", ", selectedSlots)}]");

        // 캐릭터 UI 생성 및 배치
        for (int i = 0; i < myCharacters.Length; i++)
        {
            int charId = myCharacters[i];
            int slotIndex = selectedSlots[i];

            GameObject charObj = Instantiate(characterPrefab, placementCanvas.transform);
            DraggableCharacter dragChar = charObj.GetComponent<DraggableCharacter>();

            if (dragChar != null)
            {
                dragChar.characterId = charId;
                dragChar.canvas = placementCanvas;

                // 이벤트 연결
                dragChar.OnDragStarted += OnCharacterDragStarted;
                dragChar.OnDragEnded += OnCharacterDragEnded;

                // 슬롯에 배치
                if (slotIndex < placementSlots.Length && placementSlots[slotIndex] != null)
                {
                    placementSlots[slotIndex].AssignCharacter(dragChar);
                }

                spawnedCharacters.Add(dragChar);
                Debug.Log($"[Placement] 캐릭터 {charId}를 슬롯 {slotIndex}에 초기 배치");
            }
        }
    }

    // 확정 버튼 설정
    private void SetupConfirmButton()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(OnConfirmButtonClicked);
            confirmButton.gameObject.SetActive(true); // 처음부터 활성화
            confirmButton.interactable = true;
            Debug.Log("[Placement] 확정 버튼 활성화");
        }
    }

    // ===================================
    // 드래그 이벤트 처리
    // ===================================

    private void OnCharacterDragStarted(DraggableCharacter character)
    {
        if (isPlacementConfirmed)
        {
            Debug.Log("[Placement] 이미 확정됨, 드래그 불가");
            return;
        }

        currentDraggingCharacter = character;
        Debug.Log($"[Placement] 캐릭터 {character.characterId} 드래그 시작");

        // 모든 슬롯 상태 초기화
        foreach (var slot in placementSlots)
        {
            if (slot != null)
            {
                if (slot.IsEmpty())
                {
                    slot.SetState(PlacementSlot.SlotState.Empty);
                }
                else
                {
                    slot.SetState(PlacementSlot.SlotState.Occupied);
                }
            }
        }
    }

    private void OnCharacterDragEnded(DraggableCharacter character)
    {
        currentDraggingCharacter = null;

        // 가장 가까운 슬롯 찾기
        PlacementSlot nearestSlot = FindNearestSlot(character.rectTransform.position);

        if (nearestSlot != null && IsWithinDropDistance(character.rectTransform.position, nearestSlot))
        {
            // 슬롯에 배치
            HandleCharacterDrop(character, nearestSlot);
        }
        else
        {
            // 원위치로 복귀
            PlacementSlot originalSlot = character.GetCurrentSlot();
            if (originalSlot != null)
            {
                character.PlaceInSlot(originalSlot);
                originalSlot.SetState(PlacementSlot.SlotState.Occupied);
                Debug.Log($"[Placement] 캐릭터 {character.characterId} 원위치 복귀");
            }
            else
            {
                // 원래 슬롯이 없으면 빈 슬롯 찾아서 배치
                PlacementSlot emptySlot = FindEmptySlot();
                if (emptySlot != null)
                {
                    emptySlot.AssignCharacter(character);
                }
            }
        }

        // 모든 호버 상태 해제
        foreach (var slot in placementSlots)
        {
            if (slot != null && slot.IsEmpty())
            {
                slot.SetState(PlacementSlot.SlotState.Empty);
            }
        }

        Debug.Log($"[Placement] 캐릭터 {character.characterId} 드래그 종료");
    }

    // 캐릭터를 슬롯에 드롭
    private void HandleCharacterDrop(DraggableCharacter character, PlacementSlot targetSlot)
    {
        PlacementSlot sourceSlot = character.GetCurrentSlot();

        if (targetSlot.IsEmpty())
        {
            // 빈 슬롯에 배치
            targetSlot.AssignCharacter(character);
            Debug.Log($"[Placement] 캐릭터 {character.characterId}를 슬롯 {targetSlot.slotIndex}에 배치");
        }
        else
        {
            // 이미 캐릭터가 있는 슬롯 → 위치 교환
            DraggableCharacter targetCharacter = targetSlot.GetCharacter();

            // 교환
            targetSlot.AssignCharacter(character);

            if (sourceSlot != null)
            {
                sourceSlot.AssignCharacter(targetCharacter);
            }
            else
            {
                // 원래 슬롯이 없으면 빈 슬롯 찾기
                PlacementSlot emptySlot = FindEmptySlot();
                if (emptySlot != null)
                {
                    emptySlot.AssignCharacter(targetCharacter);
                }
            }

            Debug.Log($"[Placement] 캐릭터 {character.characterId}와 {targetCharacter.characterId} 위치 교환");
        }
    }

    // 드래그 중 가장 가까운 슬롯 하이라이트
    private void UpdateNearestSlotHighlight()
    {
        if (currentDraggingCharacter == null) return;

        Vector3 charPos = currentDraggingCharacter.rectTransform.position;
        PlacementSlot nearestSlot = FindNearestSlot(charPos);

        // 모든 슬롯 호버 해제
        foreach (var slot in placementSlots)
        {
            if (slot != null)
            {
                if (slot.IsEmpty())
                {
                    slot.SetState(PlacementSlot.SlotState.Empty);
                }
                else if (slot != nearestSlot)
                {
                    slot.SetState(PlacementSlot.SlotState.Occupied);
                }
            }
        }

        // 가장 가까운 슬롯만 호버 표시
        if (nearestSlot != null && IsWithinDropDistance(charPos, nearestSlot))
        {
            nearestSlot.SetState(PlacementSlot.SlotState.Hover);
        }
    }

    // 가장 가까운 슬롯 찾기
    private PlacementSlot FindNearestSlot(Vector3 position)
    {
        PlacementSlot nearest = null;
        float minDistance = float.MaxValue;

        foreach (var slot in placementSlots)
        {
            if (slot != null)
            {
                float distance = Vector3.Distance(position, slot.transform.position);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearest = slot;
                }
            }
        }

        return nearest;
    }

    // 드롭 가능 거리 확인
    private bool IsWithinDropDistance(Vector3 charPos, PlacementSlot slot)
    {
        if (slot == null) return false;

        float distance = Vector3.Distance(charPos, slot.transform.position);
        float threshold = 100f; // 픽셀 단위 거리 (조정 가능)

        return distance < threshold;
    }

    // 빈 슬롯 찾기
    private PlacementSlot FindEmptySlot()
    {
        foreach (var slot in placementSlots)
        {
            if (slot != null && slot.IsEmpty())
            {
                return slot;
            }
        }
        return null;
    }

    // ===================================
    // 배치 확정
    // ===================================

    private void OnConfirmButtonClicked()
    {
        if (isPlacementConfirmed) return;

        Debug.Log($"[Placement] 확정 버튼 클릭");
        CompletePlacement();
    }

    private void CompletePlacement()
    {
        if (isPlacementConfirmed) return;
        isPlacementConfirmed = true;

        Debug.Log($"[Placement] 배치 확정");

        // 모든 캐릭터 드래그 비활성화
        foreach (var character in spawnedCharacters)
        {
            if (character != null)
            {
                character.enabled = false; // 드래그 이벤트 비활성화
            }
        }

        // 확정 버튼 비활성화
        if (confirmButton != null)
        {
            confirmButton.interactable = false;
        }

        // 모든 슬롯 색상을 초록색으로 (확정 표시)
        foreach (var slot in placementSlots)
        {
            if (slot != null && !slot.IsEmpty())
            {
                slot.SetState(PlacementSlot.SlotState.Occupied);
            }
        }

        // 배치 정보 저장
        SavePlacementToRoomProperties();

        // 이벤트 발생
        OnPlacementCompleted?.Invoke();
    }

    // 배치 정보 저장
    private void SavePlacementToRoomProperties()
    {
        // 현재 배치 상태를 배열로 변환
        Dictionary<int, int> placements = new Dictionary<int, int>();

        for (int i = 0; i < placementSlots.Length; i++)
        {
            if (placementSlots[i] != null)
            {
                DraggableCharacter character = placementSlots[i].GetCharacter();
                if (character != null)
                {
                    placements[character.characterId] = i;
                }
            }
        }

        int[] placementArray = new int[placements.Count * 2];
        int index = 0;
        foreach (var kvp in placements)
        {
            placementArray[index++] = kvp.Key;
            placementArray[index++] = kvp.Value;
        }

        string key = PROP_PLACEMENT + PhotonNetwork.LocalPlayer.ActorNumber;
        Hashtable props = new Hashtable { { key, placementArray } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        Debug.Log($"[Placement] 배치 정보 저장: {key} = [{string.Join(", ", placementArray)}]");
    }

    // ===================================
    // Photon 콜백
    // ===================================

    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        if (changedProps.ContainsKey(PROP_TEAM_SIDE))
        {
            TeamSide side = (TeamSide)(int)changedProps[PROP_TEAM_SIDE];
            playerTeams[targetPlayer.ActorNumber] = side;

            if (targetPlayer.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
            {
                myTeamSide = side;
                Debug.Log($"[Placement] 내 진영 확정: {myTeamSide}");
            }
        }

        if (changedProps.ContainsKey(PROP_PLACEMENT))
        {
            if (PhotonNetwork.IsMasterClient)
            {
                CheckAllPlacementsDone();
            }
        }
    }

    private void CheckAllPlacementsDone()
    {
        int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        int completedPlayers = 0;

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_PLACEMENT + player.ActorNumber;
            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key))
            {
                completedPlayers++;
            }
        }

        Debug.Log($"[MasterClient] 배치 완료 현황: {completedPlayers}/{totalPlayers}");

        if (completedPlayers == totalPlayers)
        {
            Debug.Log($"[MasterClient] 모든 플레이어 배치 완료! 전투 페이즈 시작");
            photonView.RPC("StartBattlePhaseRPC", RpcTarget.All);
        }
    }

    [PunRPC]
    private void StartBattlePhaseRPC()
    {
        Debug.Log($"[Placement] 배치 페이즈 종료, 전투 페이즈로 전환");

        // TODO: 실제 3D 캐릭터 스폰
        // SpawnCharacters();

        if (gameManager != null)
        {
            gameManager.OnPlacementPhaseCompleted();
        }
    }
}


