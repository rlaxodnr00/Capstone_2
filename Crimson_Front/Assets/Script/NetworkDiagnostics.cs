using UnityEngine;
using Photon.Pun;

/// <summary>
/// 네트워크 오브젝트의 소유권과 상태를 디버깅하는 스크립트
/// Scene의 아무 오브젝트에나 붙여서 Console 로그를 확인하세요.
/// </summary>
public class NetworkDiagnostics : MonoBehaviour
{
    [Header("진단 설정")]
    public bool autoRunOnStart = true;
    public KeyCode diagnosticsKey = KeyCode.F1;
    
    void Start()
    {
        if (autoRunOnStart)
        {
            Invoke("RunDiagnostics", 2f); // 2초 후 자동 실행
        }
    }
    
    void Update()
    {
        if (Input.GetKeyDown(diagnosticsKey))
        {
            RunDiagnostics();
        }
    }
    
    public void RunDiagnostics()
    {
        Debug.Log("========== 네트워크 진단 시작 ==========");
        Debug.Log($"로컬 플레이어: Actor#{PhotonNetwork.LocalPlayer.ActorNumber}");
        Debug.Log($"마스터 클라이언트: {PhotonNetwork.IsMasterClient}");
        Debug.Log($"방 인원: {PhotonNetwork.CurrentRoom.PlayerCount}명");
        Debug.Log("=======================================");
        
        // 모든 PhotonView 찾기
        //PhotonView[] allPhotonViews = FindObjectsOfType<PhotonView>();
        PhotonView[] allPhotonViews = FindObjectsOfType<PhotonView>();
        Debug.Log($"씬의 총 PhotonView 개수: {allPhotonViews.Length}");
        Debug.Log("---------------------------------------");
        
        foreach (PhotonView pv in allPhotonViews)
        {
            string ownerInfo = pv.Owner != null ? $"Actor#{pv.Owner.ActorNumber}" : "없음";
            string isMineInfo = pv.IsMine ? "O 내 것" : "X 다른 플레이어";
            
            Debug.Log($"오브젝트: {pv.gameObject.name}");
            Debug.Log($"  - ViewID: {pv.ViewID}");
            Debug.Log($"  - Owner: {ownerInfo}");
            Debug.Log($"  - IsMine: {isMineInfo}");
            Debug.Log($"  - 위치: {pv.transform.position}");
            
            // PlayerMovement3D 확인
            PlayerMovement3D movement = pv.GetComponent<PlayerMovement3D>();
            if (movement != null)
            {
                Debug.Log($"  - PlayerMovement3D: 있음");
            }
            
            Debug.Log("---------------------------------------");
        }
        
        Debug.Log("========== 네트워크 진단 완료 ==========");
    }
}


