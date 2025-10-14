using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using System.Linq;
using System;

// 캐릭터 배치 페이즈의 로직을 관리합니다.
// 진영 할당, 배치 상태, 타이머, 네트워크 동기화를 담당합니다.
public class InGamePlacementManager : MonoBehaviourPunCallbacks
{
    // === 상수 키 정의 ===
    private const string PROP_CHAR_SELECTION = "CS";     // 캐릭터 선택 결과
    private const string PROP_TEAM_SIDE = "TeamSide";    // 팀 진영 (0: Left, 1: Right)
    private const string PROP_PLACEMENT = "Placement";   // 배치 결과

    // === 진영 정의 ===
    public enum TeamSide
    {
        Left = 0,   // 왼쪽 진영
        Right = 1   // 오른쪽 진영
    }

    [Header("References")]
    public InGameManager gameManager;
    public InGamePlacementUI placementUI;

    [Header("Placement Settings")]
    public float placementTimeLimit = 15.0f; // 배치 제한 시간 (초)
    private float currentTime = 0f;
    public const int PLACEMENT_SLOTS = 5; // 배치 가능 장소 개수

    [Header("Placement Positions")]
    public Transform[] leftPlacementSlots = new Transform[PLACEMENT_SLOTS];   // 왼쪽 진영 배치 위치
    public Transform[] rightPlacementSlots = new Transform[PLACEMENT_SLOTS];  // 오른쪽 진영 배치 위치

    [Header("Camera Settings")]
    public Transform leftCameraPosition;   // 왼쪽 진영 카메라 위치
    public Transform rightCameraPosition;  // 오른쪽 진영 카메라 위치
    public Camera mainCamera;              // 메인 카메라 (null이면 Camera.main 사용)

    // === 플레이어 진영 정보 ===
    private Dictionary<int, TeamSide> playerTeams = new Dictionary<int, TeamSide>();
    private TeamSide myTeamSide;

    // === 선택 정보 ===
    private Dictionary<int, int[]> playerSelections = new Dictionary<int, int[]>();
    private int[] myCharacters; // 내가 선택한 캐릭터 ID 배열

    // === 배치 상태 ===
    private Dictionary<int, int> characterPlacements = new Dictionary<int, int>(); // <캐릭터ID, 슬롯Index>
    private int currentSelectedCharacter = -1; // 현재 선택된 캐릭터 ID (-1: 없음)
    private bool isPlacementDone = false;

    // === 이벤트 ===
    public event Action<float> OnTimerUpdate; // 타이머 업데이트
    public event Action<int> OnCharacterSelected; // 캐릭터 선택
    public event Action<Dictionary<int, int>> OnPlacementChanged; // 배치 변경
    public event Action<bool> OnConfirmationStateChanged; // 확정 가능 여부
    public event Action OnPlacementCompleted; // 배치 확정 완료

    void Update()
    {
        // 배치 UI가 활성화되어 있으면 타이머 감소
        if (!isPlacementDone)
        {
            currentTime -= Time.deltaTime;
            OnTimerUpdate?.Invoke(currentTime);

            // 시간 초과 시 자동 배치
            if (currentTime <= 0f)
            {
                currentTime = 0f;
                Debug.Log($"[Placement] 시간 초과! 자동 배치 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
                AutoPlaceRemainingCharacters();
                CompletePlacement(true);
            }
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

        // 3. 카메라 설정 (진영에 따라)
        SetupCameraForTeam();

        // 4. 타이머 시작
        currentTime = placementTimeLimit;
        Debug.Log($"[Placement] 배치 제한 시간: {placementTimeLimit}초");

        // 5. UI 초기화
        if (placementUI != null)
        {
            placementUI.InitializePlacementUI(myCharacters, myTeamSide);
        }
    }

    // ===================================
    // 1) 선택 정보 로드
    // ===================================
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
                else
                {
                    Debug.Log($"[Placement] Actor#{player.ActorNumber}: [{string.Join(", ", selection)}]");
                }
            }
        }

        Debug.Log("[Placement] ==========================================");
    }

    // ===================================
    // 2) 진영 할당
    // ===================================
    private void AssignTeamSides()
    {
        // 마스터 클라이언트가 진영 할당 (한 번만)
        if (PhotonNetwork.IsMasterClient)
        {
            // 이미 할당되었는지 확인
            bool alreadyAssigned = PhotonNetwork.CurrentRoom.Players.Values
                .All(p => p.CustomProperties.ContainsKey(PROP_TEAM_SIDE));

            if (!alreadyAssigned)
            {
                Debug.Log("[MasterClient] 진영 할당 시작");
                AssignTeamSidesAsMaster();
            }
        }

        // 내 진영 확인
        if (PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(PROP_TEAM_SIDE))
        {
            myTeamSide = (TeamSide)(int)PhotonNetwork.LocalPlayer.CustomProperties[PROP_TEAM_SIDE];
            Debug.Log($"[Placement] 내 진영: {myTeamSide}");
        }
        else
        {
            Debug.LogWarning("[Placement] 진영이 할당되지 않았습니다! 대기 중...");
        }
    }

    // 마스터가 진영 할당 실행
    private void AssignTeamSidesAsMaster()
    {
        var players = PhotonNetwork.CurrentRoom.Players.Values.OrderBy(p => p.ActorNumber).ToList();

        // 방법 1: 마스터는 왼쪽, 나머지는 오른쪽
        for (int i = 0; i < players.Count; i++)
        {
            TeamSide side = (i == 0) ? TeamSide.Left : TeamSide.Right;

            Hashtable props = new Hashtable
            {
                { PROP_TEAM_SIDE, (int)side }
            };
            players[i].SetCustomProperties(props);

            playerTeams[players[i].ActorNumber] = side;
            Debug.Log($"[MasterClient] Actor#{players[i].ActorNumber} → {side} 진영 할당");
        }

        // 방법 2: 랜덤 할당 (주석 처리)
        // TeamSide[] sides = { TeamSide.Left, TeamSide.Right };
        // for (int i = 0; i < Mathf.Min(players.Count, 2); i++)
        // {
        //     int randomIndex = UnityEngine.Random.Range(0, 2);
        //     TeamSide side = sides[randomIndex];
        //     // ... 할당 로직
        // }
    }

    // 플레이어 프로퍼티 변경 시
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

                // UI 업데이트
                if (placementUI != null)
                {
                    placementUI.UpdateTeamSideUI(myTeamSide);
                }
            }
        }

        // 배치 정보 업데이트
        if (changedProps.ContainsKey(PROP_PLACEMENT))
        {
            CheckAllPlacementsDone();
        }
    }

    // ===================================
    // 3) 카메라 설정
    // ===================================

    private void SetupCameraForTeam()
    {
        // 메인 카메라 가져오기
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null)
        {
            Debug.LogError("[Placement] 메인 카메라를 찾을 수 없습니다!");
            return;
        }

        // 진영에 따라 카메라 위치/회전 설정
        Transform targetCameraTransform = (myTeamSide == TeamSide.Left) ? leftCameraPosition : rightCameraPosition;

        if (targetCameraTransform != null)
        {
            // 카메라 위치 및 회전 설정
            mainCamera.transform.position = targetCameraTransform.position;
            mainCamera.transform.rotation = targetCameraTransform.rotation;

            Debug.Log($"[Placement] 카메라 설정 완료: {myTeamSide} 진영 (위치: {targetCameraTransform.position})");
        }
        else
        {
            // 카메라 위치가 설정되지 않은 경우 기본 위치 사용
            Vector3 defaultPosition = GetDefaultCameraPosition(myTeamSide);
            Quaternion defaultRotation = GetDefaultCameraRotation(myTeamSide);

            mainCamera.transform.position = defaultPosition;
            mainCamera.transform.rotation = defaultRotation;

            Debug.LogWarning($"[Placement] 카메라 Transform이 설정되지 않아 기본 위치 사용: {myTeamSide} 진영");
        }
    }

    // 기본 카메라 위치 (Transform이 없을 경우)
    private Vector3 GetDefaultCameraPosition(TeamSide side)
    {
        if (side == TeamSide.Left)
        {
            // 왼쪽 진영: 왼쪽에서 오른쪽을 바라보는 위치
            return new Vector3(-10f, 5f, 0f);
        }
        else
        {
            // 오른쪽 진영: 오른쪽에서 왼쪽을 바라보는 위치
            return new Vector3(10f, 5f, 0f);
        }
    }

    // 기본 카메라 회전 (Transform이 없을 경우)
    private Quaternion GetDefaultCameraRotation(TeamSide side)
    {
        if (side == TeamSide.Left)
        {
            // 왼쪽 진영: 오른쪽을 바라봄 (자기 진영 배치 위치)
            return Quaternion.Euler(30f, 90f, 0f);
        }
        else
        {
            // 오른쪽 진영: 왼쪽을 바라봄
            return Quaternion.Euler(30f, -90f, 0f);
        }
    }

    // ===================================
    // 4) 배치 입력 처리
    // ===================================

    // 캐릭터 버튼 클릭 (UI에서 호출)
    public void HandleCharacterButtonClick(int characterId)
    {
        if (isPlacementDone)
        {
            Debug.Log($"[Placement] 이미 배치 확정됨, 입력 무시");
            return;
        }

        // 토글: 같은 캐릭터를 다시 클릭하면 선택 해제
        if (currentSelectedCharacter == characterId)
        {
            currentSelectedCharacter = -1;
            Debug.Log($"[Placement] 캐릭터 {characterId} 선택 해제");
        }
        else
        {
            currentSelectedCharacter = characterId;
            Debug.Log($"[Placement] 캐릭터 {characterId} 선택");
        }

        OnCharacterSelected?.Invoke(currentSelectedCharacter);
    }

    // 배치 슬롯 클릭 (UI에서 호출)
    public void HandlePlacementSlotClick(int slotIndex)
    {
        if (isPlacementDone)
        {
            Debug.Log($"[Placement] 이미 배치 확정됨, 입력 무시");
            return;
        }

        // 캐릭터가 선택되지 않았으면 무시
        if (currentSelectedCharacter == -1)
        {
            Debug.Log($"[Placement] 캐릭터를 먼저 선택하세요");
            return;
        }

        // 슬롯 범위 확인
        if (slotIndex < 0 || slotIndex >= PLACEMENT_SLOTS)
        {
            Debug.LogError($"[Placement] 잘못된 슬롯 인덱스: {slotIndex}");
            return;
        }

        // 배치 실행
        PlaceCharacter(currentSelectedCharacter, slotIndex);
    }

    // 캐릭터 배치
    private void PlaceCharacter(int characterId, int slotIndex)
    {
        // 재배치: 해당 슬롯에 다른 캐릭터가 있으면 제거
        var existingChar = characterPlacements.FirstOrDefault(kvp => kvp.Value == slotIndex);
        if (existingChar.Key != 0)
        {
            characterPlacements.Remove(existingChar.Key);
            Debug.Log($"[Placement] 슬롯 {slotIndex}의 캐릭터 {existingChar.Key} 제거");
        }

        // 새 배치
        characterPlacements[characterId] = slotIndex;
        Debug.Log($"[Placement] 캐릭터 {characterId}를 슬롯 {slotIndex}에 배치");

        // 선택 해제
        currentSelectedCharacter = -1;

        // UI 업데이트
        OnCharacterSelected?.Invoke(-1);
        OnPlacementChanged?.Invoke(characterPlacements);

        // 확정 버튼 상태 업데이트
        bool allPlaced = (characterPlacements.Count == myCharacters.Length);
        OnConfirmationStateChanged?.Invoke(allPlaced);
    }

    // ===================================
    // 5) 배치 확정
    // ===================================

    // 확정 버튼 클릭 (UI에서 호출)
    public void HandleConfirmPlacement()
    {
        if (isPlacementDone)
        {
            Debug.Log($"[Placement] 이미 배치 확정됨");
            return;
        }

        if (characterPlacements.Count != myCharacters.Length)
        {
            Debug.LogWarning($"[Placement] 모든 캐릭터를 배치해야 확정할 수 있습니다 ({characterPlacements.Count}/{myCharacters.Length})");
            return;
        }

        CompletePlacement(false);
    }

    // 배치 완료 처리
    private void CompletePlacement(bool isTimeout)
    {
        if (isPlacementDone) return;
        isPlacementDone = true;

        if (isTimeout)
        {
            Debug.Log($"[Placement] 타임아웃으로 배치 확정");
        }
        else
        {
            Debug.Log($"[Placement] 사용자 확정으로 배치 완료");
        }

        // 배치 정보를 Room Custom Properties에 저장
        SavePlacementToRoomProperties();

        // UI 마무리
        OnPlacementCompleted?.Invoke();
    }

    // 시간 초과 시 미배치 캐릭터 자동 배치
    private void AutoPlaceRemainingCharacters()
    {
        Debug.Log($"[Placement] 미배치 캐릭터 자동 배치 시작");

        // 배치되지 않은 캐릭터 찾기
        var unplacedCharacters = myCharacters.Where(c => !characterPlacements.ContainsKey(c)).ToList();

        // 빈 슬롯 찾기
        var usedSlots = characterPlacements.Values.ToHashSet();
        var emptySlots = Enumerable.Range(0, PLACEMENT_SLOTS).Where(i => !usedSlots.Contains(i)).ToList();

        // 랜덤 배치
        for (int i = 0; i < unplacedCharacters.Count && i < emptySlots.Count; i++)
        {
            int charId = unplacedCharacters[i];
            int slotIndex = emptySlots[UnityEngine.Random.Range(0, emptySlots.Count)];

            characterPlacements[charId] = slotIndex;
            emptySlots.Remove(slotIndex);

            Debug.Log($"[Placement] 자동 배치: 캐릭터 {charId} → 슬롯 {slotIndex}");
        }

        // UI 업데이트
        OnPlacementChanged?.Invoke(characterPlacements);
    }

    // 배치 정보 저장
    private void SavePlacementToRoomProperties()
    {
        // Dictionary를 배열로 변환 (직렬화 가능하도록)
        // [charId1, slotIndex1, charId2, slotIndex2, ...]
        int[] placementArray = new int[characterPlacements.Count * 2];
        int index = 0;
        foreach (var kvp in characterPlacements)
        {
            placementArray[index++] = kvp.Key;
            placementArray[index++] = kvp.Value;
        }

        string key = PROP_PLACEMENT + PhotonNetwork.LocalPlayer.ActorNumber;
        Hashtable props = new Hashtable
        {
            { key, placementArray }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        Debug.Log($"[Placement] 배치 정보 저장: {key} = [{string.Join(", ", placementArray)}]");
    }

    // ===================================
    // 6) 모든 플레이어 배치 완료 확인
    // ===================================

    private void CheckAllPlacementsDone()
    {
        // 마스터만 체크
        if (!PhotonNetwork.IsMasterClient) return;

        int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        int completedPlayers = 0;

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_PLACEMENT + player.ActorNumber;
            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key))
            {
                completedPlayers++;
                Debug.Log($"[MasterClient] Actor#{player.ActorNumber}: 배치 완료");
            }
        }

        Debug.Log($"[MasterClient] 배치 완료 현황: {completedPlayers}/{totalPlayers}");

        // 모두 완료 시 전투 페이즈로 전환
        if (completedPlayers == totalPlayers)
        {
            Debug.Log($"[MasterClient] 모든 플레이어 배치 완료! 전투 페이즈 시작 RPC 전송");
            photonView.RPC("StartBattlePhaseRPC", RpcTarget.All);
        }
    }

    [PunRPC]
    private void StartBattlePhaseRPC()
    {
        Debug.Log($"[Placement] 배치 페이즈 종료, 전투 페이즈로 전환 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");

        // TODO: 캐릭터 실제 스폰 (배치 위치에 따라)
        SpawnCharactersAtPlacedPositions();

        // 게임 매니저에게 알림
        if (gameManager != null)
        {
            gameManager.OnPlacementPhaseCompleted();
        }
    }

    // ===================================
    // 7) 캐릭터 스폰
    // ===================================

    private void SpawnCharactersAtPlacedPositions()
    {
        Debug.Log($"[Placement] 배치 위치에 캐릭터 스폰 시작");

        // TODO: 실제 캐릭터 프리팹 생성
        // 각 플레이어의 배치 정보를 읽어와서 해당 위치에 스폰

        foreach (var kvp in characterPlacements)
        {
            int characterId = kvp.Key;
            int slotIndex = kvp.Value;

            Vector3 spawnPos = GetPlacementPosition(myTeamSide, slotIndex);
            Debug.Log($"[Placement] 캐릭터 {characterId}를 위치 {spawnPos}에 스폰");

            // TODO: PhotonNetwork.Instantiate로 캐릭터 생성
        }
    }

    // 배치 위치 가져오기
    public Vector3 GetPlacementPosition(TeamSide side, int slotIndex)
    {
        Transform[] slots = (side == TeamSide.Left) ? leftPlacementSlots : rightPlacementSlots;

        if (slots != null && slotIndex >= 0 && slotIndex < slots.Length && slots[slotIndex] != null)
        {
            return slots[slotIndex].position;
        }

        // 기본 위치 반환
        float x = (side == TeamSide.Left) ? -5f : 5f;
        float z = slotIndex * 2f - 4f;
        return new Vector3(x, 0, z);
    }

    // ===================================
    // 유틸리티
    // ===================================

    public TeamSide GetMyTeamSide()
    {
        return myTeamSide;
    }

    public int[] GetMyCharacters()
    {
        return myCharacters;
    }

    public Dictionary<int, int> GetCurrentPlacements()
    {
        return characterPlacements;
    }

    public int GetCurrentSelectedCharacter()
    {
        return currentSelectedCharacter;
    }
}

