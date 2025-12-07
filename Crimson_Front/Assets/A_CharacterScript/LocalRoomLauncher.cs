using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class LocalRoomLauncher : MonoBehaviourPunCallbacks
{
    [Tooltip("테스트용 로컬 룸 이름. 같은 이름을 에디터와 빌드에서 사용하세요.")]
    [SerializeField] private string testRoomName = "LocalTestRoom";
    [Tooltip("룸 최대 플레이어 수 (로컬 테스트 시 2로 설정 권장)")]
    [SerializeField] private byte maxPlayers = 2;

    private void Start()
    {
        if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.AutomaticallySyncScene = true;
            PhotonNetwork.ConnectUsingSettings();
            Debug.Log("[LocalRoomLauncher] Connecting to Photon...");
        }
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("[LocalRoomLauncher] Connected to Master. Joining/Creating local room...");
        RoomOptions opts = new RoomOptions { MaxPlayers = maxPlayers, IsVisible = false, IsOpen = true };
        PhotonNetwork.JoinOrCreateRoom(testRoomName, opts, TypedLobby.Default);
    }

    public override void OnJoinedRoom()
    {
        Debug.Log($"[LocalRoomLauncher] Joined room '{PhotonNetwork.CurrentRoom.Name}' (Actor #{PhotonNetwork.LocalPlayer.ActorNumber})");
        // 룸에 들어간 직후 자동으로 게임 로직이 시작되도록 하려면
        // 예: BattleManager 또는 TeamManager에 진입 트리거를 호출하거나, 씬을 전환하세요.
        // FindObjectOfType<BattleManager>()?.Start(); // 필요하면 호출 (사용중인 흐름에 맞게 수정)
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        Debug.LogError($"[LocalRoomLauncher] JoinRoomFailed: {returnCode} / {message}");
    }
}