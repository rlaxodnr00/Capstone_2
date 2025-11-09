using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using System.Linq;
using System;

// 씬 내 로딩 → 캐릭터 선택 → 맵 세팅 단계까지의 흐름을 관리합니다.
public class GameSceneManager : MonoBehaviourPunCallbacks
{
    // === 상수 키 정의 ===
    private const string PROP_READY = "Rdy";        // 로딩 완료 여부(Room Player Custom Property)
    private const string PROP_CHAR_SELECTION = "CS"; // 캐릭터 선택 결과(Room Custom Property, per-player)

    // 로딩 상태(UI에 전달): <준비 인원 수, 총 인원 수>
    public event Action<int, int> OnLoadingStatusUpdated;

    [Header("UI References")]
    public GameObject loadingUI;        // 로딩 화면 UI 루트
    public GameObject characterSelectUI; // 캐릭터 선택 화면 UI 루트

    [Header("Character Select Settings")]
    public float selectTimeLimit = 20.0f; // 선택 제한 시간(초)
    private float currentTime = 0f;
    public event Action<float> OnTimerUpdate; // 타이머 값을 UI에 전달

    // 로컬 플레이어가 선택한 캐릭터 ID 목록(1~5)
    private List<int> selectedCharacters = new List<int>();
    private bool isSelectionDone = false;
    private readonly int maxCharacters = 5; // 총 캐릭터 수
    private readonly int MAX_SELECTION_COUNT = 2; // 최대 선택 개수

    // (미사용) 과거 버전 잔존 필드
    public CharacterSelectUI[] characterButtons;

    // UI에게 선택 변경 알리기
    public event Action<List<int>> OnSelectionChanged;
    // UI에게 확정 가능 여부 알리기
    public event Action<bool> OnConfirmationStateChanged; // true: 확정 가능, false: 불가
    // CharacterSelectUI UI 완료 콜백 이벤트
    public event Action OnSelectionCompleted;
    

    void Start()
    {
        // 초기 UI 상태: 로딩 ON, 선택 OFF
        loadingUI.SetActive(true);
        characterSelectUI.SetActive(false);

        // 씬 진입 직후, 리소스 로딩 시뮬레이션 후 Ready 설정
        StartCoroutine(SimulateResourceLoading(2.0f));
    }

    void Update()
    {
        // 선택 UI가 열려 있으면 타이머 감소/갱신 (로컬 플레이어 확정 여부와 무관하게 모든 플레이어 대기)
        if (characterSelectUI.activeSelf)
        {
            currentTime -= Time.deltaTime;
            OnTimerUpdate?.Invoke(currentTime);

            // 시간 초과 시 자동 확정 (아직 확정하지 않은 경우만)
            if (currentTime <= 0f && !isSelectionDone)
            {
                currentTime = 0f;
                Debug.Log($"[Timer] 시간 초과! 자동 확정 처리 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
                CompleteCharacterSelection(true); // 시간초과 시 자동 확정
            }
        }
    }

    // ===================================
    // 1) 로딩 완료 처리 (시뮬레이션)
    // ===================================

    // 임시 로딩 지연 코루틴
    IEnumerator SimulateResourceLoading(float delay)
    {
        Debug.Log($"[Loading] 리소스 로딩 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, 대기시간: {delay}초)");
        yield return new WaitForSeconds(delay); // 리소스 로딩 시간 (실제 게임에서는 실제 로딩 완료 콜백)

        // 지연 후 Ready 설정
        Debug.Log($"[Loading] 리소스 로딩 완료, Ready 설정 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        SetPlayerReady(true);
    }

    // 로컬 플레이어 Ready 플래그 설정
    private void SetPlayerReady(bool ready)
    {
        Hashtable props = new Hashtable
        {
            { PROP_READY, ready }
        };
        PhotonNetwork.LocalPlayer.SetCustomProperties(props);
        Debug.Log($"[Ready] 플레이어 Ready 상태 설정 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, Ready: {ready})");
    }

    // 플레이어 프로퍼티 변경 시: 로딩 상태 갱신 및 모두 준비 여부 확인
    public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        Debug.Log($"[Photon] OnPlayerPropertiesUpdate 호출 (변경된 플레이어: Actor#{targetPlayer.ActorNumber})");

        if (changedProps.ContainsKey(PROP_READY))
        {
            bool readyValue = (bool)changedProps[PROP_READY];
            Debug.Log($"[Ready] Actor#{targetPlayer.ActorNumber}의 Ready 상태 변경: {readyValue}");

            // 전체 로딩 카운트 갱신
            UpdateLoadingStatus();

            // 마스터가 모두 준비됐는지 확인 후, 선택 페이즈 시작 방송
            if (PhotonNetwork.IsMasterClient)
            {
                Debug.Log($"[MasterClient] 전체 플레이어 Ready 여부 체크 시작");
                CheckAllPlayersReadyAndProceed();
            }
        }

        // PROP_CHAR_SELECTION은 Room Property로 전달되므로, 해당 이벤트는 OnRoomPropertiesUpdate에서 처리됩니다.
    }


    private void UpdateLoadingStatus()
    {
        int readyCount = 0;
        int totalCount = 0;

        // 현재 방에 있는 모든 플레이어 순회
        foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            totalCount++;
            // Ready 여부 체크
            if (player.CustomProperties.ContainsKey(PROP_READY) && (bool)player.CustomProperties[PROP_READY])
            {
                readyCount++;
                Debug.Log($"[Loading] Actor#{player.ActorNumber}: Ready");
            }
            else
            {
                Debug.Log($"[Loading] Actor#{player.ActorNumber}: Not Ready");
            }
        }

        // UI에 로딩 현황 전달
        OnLoadingStatusUpdated?.Invoke(readyCount, totalCount);

        Debug.Log($"[Loading] 전체 로딩 상태: {readyCount}/{totalCount} 준비 완료");
    }


    private void CheckAllPlayersReadyAndProceed()
    {
        int readyCount = 0;
        int totalCount = 0;

        // 방의 모든 플레이어 Ready 여부 확인
        foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            totalCount++;
            if (player.CustomProperties.ContainsKey(PROP_READY) && (bool)player.CustomProperties[PROP_READY])
            {
                readyCount++;
            }
        }

        Debug.Log($"[MasterClient] Ready 체크 결과: {readyCount}/{totalCount} (최소 요구: 2명)");

        // 전원 준비(최소 2인 이상) 시 선택 페이즈 시작
        if (readyCount == totalCount && totalCount >= 2)
        {
            Debug.Log($"[MasterClient] 모든 플레이어 Ready, 캐릭터 선택 페이즈 시작 RPC 전송");
            photonView.RPC("StartCharacterSelectRPC", RpcTarget.All);
        }
        else
        {
            Debug.Log($"[MasterClient] 아직 준비 안된 플레이어 존재 ({totalCount - readyCount}명 대기 중)");
        }
    }


    // ===================================
    // 2) 캐릭터 선택 시작 및 타이머 시작
    // ===================================

    [PunRPC]
    public void StartCharacterSelectRPC()
    {
        Debug.Log($"[RPC] StartCharacterSelectRPC 수신 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");

        // 이미 선택을 완료한 경우 UI만 업데이트하고 리턴 (중복 실행 방지)
        if (isSelectionDone)
        {
            loadingUI.SetActive(false);
            characterSelectUI.SetActive(true);
            Debug.Log($"[Selection] 이미 선택 완료 상태, UI만 업데이트 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            return;
        }

        loadingUI.SetActive(false);
        characterSelectUI.SetActive(true);
        isSelectionDone = false;

        // 타이머 초기화
        currentTime = selectTimeLimit;
        Debug.Log($"[Selection] 캐릭터 선택 UI 활성화, 타이머 시작 (제한시간: {selectTimeLimit}초, ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
    }

    // (구버전) 미사용 입력 핸들러 보관
    public void OnCharacterSelected(int characterID)
    {
        if (isSelectionDone) return;

        if (selectedCharacters.Contains(characterID))
        {
            selectedCharacters.Remove(characterID); // 선택 해제
        }
        else if (selectedCharacters.Count < 2) // 최대 2개까지만 선택
        {
            selectedCharacters.Add(characterID); // 선택 추가
        }

        // TODO: 선택된 캐릭터 UI 하이라이트/표시 기능 추가
        Debug.Log($"현재 선택된 캐릭터: {string.Join(", ", selectedCharacters)}");

        // (옵션) 2개 선택 완료 시 바로 완료 처리하도록 처리
        if (selectedCharacters.Count == 2)
        {
            CompleteCharacterSelection(false);
        }
    }

    // 선택 확정(확정 버튼/시간 초과)
    public void CompleteCharacterSelection(bool isTimeout)
    {
        if (isSelectionDone)
        {
            Debug.Log($"[Selection] 이미 확정 완료 상태, 중복 호출 무시 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            return;
        }

        isSelectionDone = true;
        Debug.Log($"[Selection] 선택 확정 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, Timeout: {isTimeout})");

        if (isTimeout)
        {
            Debug.Log($"[Selection] 시간 초과. 자동 선택 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            OnConfirmationStateChanged?.Invoke(false); // 확정 버튼 비활성
            // 2개가 될 때까지 랜덤 채우기
            while (selectedCharacters.Count < 2)
            {
                int randomCharId;
                do
                {
                    // 1 ~ maxCharacters 범위에서 중복되지 않게 선택
                    randomCharId = UnityEngine.Random.Range(1, maxCharacters + 1);
                } while (selectedCharacters.Contains(randomCharId));

                selectedCharacters.Add(randomCharId);
                Debug.Log($"[Selection] 랜덤 캐릭터 {randomCharId} 자동 선택 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            }
        }

        Debug.Log($"[Selection] 최종 선택 확정: [{string.Join(", ", selectedCharacters)}] (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");

        // 자신의 선택 결과를 Room Custom Properties에 기록
        Hashtable props = new Hashtable
        {
            { PROP_CHAR_SELECTION + PhotonNetwork.LocalPlayer.ActorNumber, selectedCharacters.ToArray() }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        Debug.Log($"[Photon] 선택 결과를 Room Properties에 저장 (Key: {PROP_CHAR_SELECTION + PhotonNetwork.LocalPlayer.ActorNumber}, ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        
        // UI에 마무리 신호
        OnSelectionCompleted?.Invoke();
        Debug.Log($"[Selection] UI 마무리 이벤트 발송 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
    }

    // 룸 커스텀 프로퍼티 변경 시: 캐릭터 선택 완료 상태를 확인
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        Debug.Log($"[Photon] OnRoomPropertiesUpdate 호출 (변경된 속성 수: {propertiesThatChanged.Count})");

        // 캐릭터 선택 결과 키가 변경되면 마스터가 완료 여부 점검
        var selectionKeys = propertiesThatChanged.Keys.Cast<string>().Where(k => k.StartsWith(PROP_CHAR_SELECTION)).ToList();
        if (selectionKeys.Any())
        {
            Debug.Log($"[Photon] 캐릭터 선택 관련 속성 변경 감지 (변경된 키: {string.Join(", ", selectionKeys)})");

            if (PhotonNetwork.IsMasterClient)
            {
                Debug.Log($"[MasterClient] 전체 플레이어 선택 완료 여부 체크 시작");
                CheckAllSelectionDone();
            }
        }
    }

    private void CheckAllSelectionDone()
    {
        int totalPlayers = PhotonNetwork.CurrentRoom.PlayerCount;
        int completedPlayers = 0;

        // 모든 플레이어의 ActorNumber 기준으로 선택 완료 여부 확인
        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_CHAR_SELECTION + player.ActorNumber;
            bool hasCompleted = PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key);

            if (hasCompleted)
            {
                var selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];
                Debug.Log($"[MasterClient] Actor#{player.ActorNumber}: 선택 완료. (선택: [{string.Join(", ", selection)}])");
                completedPlayers++;
            }
            else
            {
                Debug.Log($"[MasterClient] Actor#{player.ActorNumber}: 선택 대기 중");
            }
        }

        bool allDone = (completedPlayers == totalPlayers);
        Debug.Log($"[MasterClient] 선택 완료 현황: {completedPlayers}/{totalPlayers}");

        if (allDone)
        {
            Debug.Log($"[MasterClient] 모든 플레이어 선택 완료. 맵 세팅 단계로 전환 RPC 전송");
            photonView.RPC("StartMapSetupRPC", RpcTarget.All);
        }
        else
        {
            Debug.Log($"[MasterClient] 아직 {totalPlayers - completedPlayers}명의 플레이어가 선택 중...");
        }
    }



    // 캐릭터 선택 버튼 클릭 시 호출(CharacterSelectUI가 위임)
    public void HandleCharacterSelectInput(int characterID)
    {
        if (isSelectionDone)
        {
            Debug.Log($"[Input] 이미 선택 확정됨, 입력 무시 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            return;
        }

        bool isAlreadySelected = selectedCharacters.Contains(characterID);

        if (isAlreadySelected)
        {
            // 토글 해제
            selectedCharacters.Remove(characterID);
            Debug.Log($"[Input] 캐릭터 {characterID} 선택 해제 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, 현재 선택: [{string.Join(", ", selectedCharacters)}])");
        }
        else if (selectedCharacters.Count < MAX_SELECTION_COUNT)
        {
            // 선택 추가
            selectedCharacters.Add(characterID);
            Debug.Log($"[Input] 캐릭터 {characterID} 선택 추가 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, 현재 선택: [{string.Join(", ", selectedCharacters)}])");
        }
        else
        {
            // 2개 이미 선택 상태에서 다른 캐릭터 클릭 시 아무 일도 일어나지 않음 (요구사항 대로)
            Debug.Log($"[Input] 이미 {MAX_SELECTION_COUNT}개 선택됨, 추가 선택 불가 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        }

        // 선택 변경 알림 → UI 체크마크 갱신
        OnSelectionChanged?.Invoke(selectedCharacters);

        // 2개 선택 시에만 확정 가능
        bool canConfirm = selectedCharacters.Count == MAX_SELECTION_COUNT;

        // 자동으로 'CompleteCharacterSelection' 호출은 확정 버튼 클릭으로 위임하므로 해당 옵션은 비활성
        // if (canConfirm) { CompleteCharacterSelection(false); } 

        Debug.Log($"[Input] 확정 버튼 상태: {(canConfirm ? "활성화" : "비활성화")} ({selectedCharacters.Count}/{MAX_SELECTION_COUNT} 선택)");

        // 확정 버튼 상태 UI에 전달
        if (!isSelectionDone)
        {
            OnConfirmationStateChanged?.Invoke(canConfirm);
        }
    }


    // 확정 버튼 클릭 시 호출(CharacterSelectUI가 위임)
    public void HandleSelectionConfirm()
    {
        Debug.Log($"[Input] 확정 버튼 클릭 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber}, 선택 개수: {selectedCharacters.Count}/{MAX_SELECTION_COUNT})");

        // 정확히 2개 선택한 경우에만 확정
        if (selectedCharacters.Count == MAX_SELECTION_COUNT && !isSelectionDone)
        {
            Debug.Log($"[Input] 확정 조건 충족, 선택 확정 처리 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
            CompleteCharacterSelection(false);
        }
        else if (isSelectionDone)
        {
            Debug.Log($"[Input] 이미 선택 확정됨 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        }
        else
        {
            Debug.Log($"[Input] 확정 조건 미충족, {MAX_SELECTION_COUNT}개를 선택해야 함 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        }
    }


    // ===================================
    // 3) InGame 씬으로 전환
    // ===================================

    [PunRPC]
    public void StartMapSetupRPC()
    {
        Debug.Log($"[RPC] StartMapSetupRPC 수신 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        Debug.Log($"[SceneTransition] 모든 플레이어 선택 완료, InGame 씬으로 전환 시작");

        // 선택 UI 비활성화
        characterSelectUI.SetActive(false);

        // 씬 전환 전 최종 정보 로깅
        LogFinalSelectionInfo();

        // 마스터 클라이언트만 씬 전환 실행 (Photon이 모든 클라이언트를 동기화하여 전환)
        if (PhotonNetwork.IsMasterClient)
        {
            Debug.Log($"[MasterClient] AllTestScene 씬 로드 명령 실행");
            //PhotonNetwork.LoadLevel("InGame"); // InGame 씬으로 전환
            PhotonNetwork.LoadLevel("AllTestScene"); // AllTestScene 씬으로 전환
            //PhotonNetwork.LoadLevel("NetworkTestScene"); 
        }
        else
        {
            Debug.Log($"[Client] 마스터의 씬 전환 대기 중...");
        }
    }

    // 씬 전환 전 모든 플레이어의 선택 정보를 로깅
    private void LogFinalSelectionInfo()
    {
        Debug.Log("========== 최종 캐릭터 선택 정보 ==========");
        Debug.Log($"총 플레이어 수: {PhotonNetwork.CurrentRoom.PlayerCount}");

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_CHAR_SELECTION + player.ActorNumber;
            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key))
            {
                int[] selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];
                Debug.Log($"Actor#{player.ActorNumber} ({player.NickName}): 선택 캐릭터 [{string.Join(", ", selection)}]");
            }
            else
            {
                Debug.LogWarning($"Actor#{player.ActorNumber} ({player.NickName}): 선택 정보 없음!");
            }
        }

        Debug.Log("==========================================");
    }
}
