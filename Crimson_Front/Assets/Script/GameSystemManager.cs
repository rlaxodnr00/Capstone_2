using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;
using System.Collections;

public class GameSystemManager : MonoBehaviourPunCallbacks
{
    // 매칭 상태를 외부에 노출하기 위한 변수
    private bool isMatching = false;
    private float matchTime = 0f;

    public bool IsMatching => isMatching;
    public float MatchTime => matchTime;

    [Header("Photon Settings")]
    public bool autoConnectOnStart = true;            // 앱 시작 시 자동 연결 여부
    public string playerNickPrefix = "Player";        // 닉네임 기본 prefix

    void Awake()
    {
        // 씬 자동 동기화 권장 (MasterClient가 LoadLevel 호출 시 다른 클라이언트도 로드됨)
        PhotonNetwork.AutomaticallySyncScene = true;
    }

    void Start()
    {
        // 닉네임(디버그용) 설정: 없으면 랜덤으로 지정
        if (string.IsNullOrEmpty(PhotonNetwork.NickName))
            PhotonNetwork.NickName = playerNickPrefix + Random.Range(1000, 9999);

        // 앱 시작 시 자동으로 Photon에 접속하여 로비에 머물도록 함
        if (autoConnectOnStart)
        {
            if (!PhotonNetwork.IsConnected)
            {
                Debug.Log("GameSystemManager: Auto connecting to Photon...");
                PhotonNetwork.ConnectUsingSettings();
            }
            else
            {
                // 이미 연결되어 있으면 로비 바로 입장 시도
                if (!PhotonNetwork.InLobby)
                {
                    PhotonNetwork.JoinLobby();
                }
            }
        }
    }

    void Update()
    {
        if (isMatching)
        {
            matchTime += Time.deltaTime;
        }
    }

    // ------------------------
    // Public API (MainMenu 등에서 호출)
    // ------------------------

    // Start 버튼 눌렀을 때: 무작위 방에 참가 시도
    public void StartMatch()
    {
        // 이미 룸에 있으면 무시 (또는 리턴)
        if (PhotonNetwork.InRoom)
        {
            Debug.Log("GameSystemManager: 이미 룸에 있음, StartMatch 무시.");
            return;
        }

        Debug.Log("GameSystemManager: StartMatch 호출 - JoinRandomRoom 시도");
        isMatching = true;
        matchTime = 0f;

        if (PhotonNetwork.IsConnectedAndReady)
        {
            PhotonNetwork.JoinRandomRoom();
        }
        else
        {
            // 연결이 아직 안되었으면 연결 후 로비에 들어가 JoinRandom 시도 (콜백 흐름)
            Debug.Log("GameSystemManager: 아직 연결 준비 안됨. ConnectUsingSettings 호출");
            PhotonNetwork.ConnectUsingSettings();
            // OnConnectedToMaster -> JoinLobby -> (OnJoinedLobby ->) JoinRandomRoom 흐름
        }
    }

    // Cancel 버튼 눌렀을 때: 룸에서 나가고 로비에 남음 (연결 유지)
    public void CancelMatch()
    {
        Debug.Log("GameSystemManager: CancelMatch 호출");
        isMatching = false;
        matchTime = 0f;

        if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom();
            // OnLeftRoom 콜백에서 추가 정리 가능
        }
        else if (PhotonNetwork.InLobby)
        {
            // 이미 로비에 있으면 그냥 상태 초기화
            Debug.Log("GameSystemManager: 이미 로비에 있음 - 매칭 플로우 중단");
        }
        else if (PhotonNetwork.IsConnected)
        {
            // 연결은 유지하되 매칭 플로우 종료 (유저가 로비 대기 중인 상태)
            Debug.Log("GameSystemManager: 연결 유지, 매칭 플로우만 중단");
        }
        else
        {
            Debug.Log("GameSystemManager: 연결 없음");
        }
    }

    // ------------------------
    // Photon 콜백
    // ------------------------

    public override void OnConnectedToMaster()
    {
        Debug.Log("Photon: OnConnectedToMaster - 마스터 서버와 연결됨.");
        // 자동으로 로비에 입장
        if (!PhotonNetwork.InLobby)
        {
            PhotonNetwork.JoinLobby();
        }
    }

    public override void OnJoinedLobby()
    {
        Debug.Log("Photon: OnJoinedLobby - 로비 입장 완료.");
        // 만약 StartMatch()가 호출되어 isMatching==true 이면 JoinRandomRoom 시도
        if (isMatching)
        {
            Debug.Log("Photon: isMatching=True -> JoinRandomRoom 시도");
            PhotonNetwork.JoinRandomRoom();
        }
    }

    public override void OnJoinRandomFailed(short returnCode, string message)
    {
        Debug.Log($"Photon: OnJoinRandomFailed - {returnCode} / {message} -> 새로운 방 생성");
        // 방이 없으면 생성 (MaxPlayers=2)
        PhotonNetwork.CreateRoom(null, new RoomOptions { MaxPlayers = 2 });
    }

    public override void OnJoinedRoom()
    {
        Debug.Log("Photon: OnJoinedRoom - 룸 입장 완료. 플레이어 수=" + PhotonNetwork.CurrentRoom.PlayerCount);

        // 룸에 들어가기만 했을 뿐, 상대가 들어올 때까지 기다려야 함
        if (PhotonNetwork.CurrentRoom.PlayerCount == 2)
        {
            // 매칭 완료 처리 (더 이상 취소 불가하게 UI에서 막도록 MainMenu가 처리)
            isMatching = false;
            matchTime = 0f;

            // MasterClient가 씬 로드를 주도
            if (PhotonNetwork.IsMasterClient)
            {
                Debug.Log("Photon: MasterClient -> 씬 로드 실행");
                PhotonNetwork.LoadLevel("GameScene"); // Build Settings에 추가되어야 함
            }
            else
            {
                Debug.Log("Photon: 대기 중 - MasterClient가 씬 로드 처리 예정");
            }
        }
        else
        {
            Debug.Log("Photon: 아직 상대 대기중...");
        }
    }

    // 다른 플레이어가 들어오면 호출
    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        Debug.Log("Photon: OnPlayerEnteredRoom - 새 플레이어 입장: " + newPlayer.NickName +
                  " / 총 인원: " + PhotonNetwork.CurrentRoom.PlayerCount);

        if (PhotonNetwork.CurrentRoom.PlayerCount == 2 && PhotonNetwork.IsMasterClient)
        {
            isMatching = false;
            matchTime = 0f;
            PhotonNetwork.LoadLevel("GameScene");
        }
    }

    public override void OnLeftRoom()
    {
        Debug.Log("Photon: OnLeftRoom - 룸을 떠남");
        // 로비에 머무는 상태로 되돌아감
        isMatching = false;
        matchTime = 0f;
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        Debug.LogWarning("Photon: OnDisconnected - " + cause);
        // 자동 복구 정책이 없는 한 연결 상태가 풀린다
        isMatching = false;
        matchTime = 0f;
    }
}
