using UnityEngine;
using Photon.Pun;

/// <summary>
/// PhotonTransformView 없이 직접 Transform을 동기화하는 스크립트
/// PhotonView의 Observed Component로 등록해야 합니다.
/// </summary>
public class NetworkTransformSync : MonoBehaviourPun, IPunObservable
{
    [Header("동기화 설정")]
    [Tooltip("위치 동기화")]
    public bool syncPosition = true;
    
    [Tooltip("회전 동기화")]
    public bool syncRotation = true;
    
    [Tooltip("스케일 동기화")]
    public bool syncScale = false;
    
    [Header("보간 설정")]
    [Tooltip("부드러운 이동 속도 (높을수록 빠름)")]
    public float positionLerpSpeed = 10f;
    
    [Tooltip("부드러운 회전 속도 (높을수록 빠름)")]
    public float rotationLerpSpeed = 10f;
    
    // 네트워크로 받은 값
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private Vector3 networkScale;
    
    // 초기화
    private bool isInitialized = false;
    
    void Start()
    {
        // 초기 값 설정
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        networkScale = transform.localScale;
        isInitialized = true;
    }
    
    void Update()
    {
        if (!isInitialized) return;
        
        // 내 오브젝트가 아니면 네트워크 값으로 보간
        if (!photonView.IsMine)
        {
            if (syncPosition)
            {
                transform.position = Vector3.Lerp(
                    transform.position,
                    networkPosition,
                    Time.deltaTime * positionLerpSpeed
                );
            }
            
            if (syncRotation)
            {
                transform.rotation = Quaternion.Lerp(
                    transform.rotation,
                    networkRotation,
                    Time.deltaTime * rotationLerpSpeed
                );
            }
            
            if (syncScale)
            {
                transform.localScale = Vector3.Lerp(
                    transform.localScale,
                    networkScale,
                    Time.deltaTime * positionLerpSpeed
                );
            }
        }
    }
    
    /// <summary>
    /// Photon이 자동으로 호출하는 데이터 송수신 메서드
    /// </summary>
    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            // 내 데이터를 네트워크로 전송
            if (syncPosition)
            {
                stream.SendNext(transform.position);
            }
            
            if (syncRotation)
            {
                stream.SendNext(transform.rotation);
            }
            
            if (syncScale)
            {
                stream.SendNext(transform.localScale);
            }
        }
        else
        {
            // 네트워크에서 데이터 수신
            if (syncPosition)
            {
                networkPosition = (Vector3)stream.ReceiveNext();
            }
            
            if (syncRotation)
            {
                networkRotation = (Quaternion)stream.ReceiveNext();
            }
            
            if (syncScale)
            {
                networkScale = (Vector3)stream.ReceiveNext();
            }
        }
    }
    
    /// <summary>
    /// Scene 뷰에서 디버그 정보 표시
    /// </summary>
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;
        if (photonView == null) return;
        
        // 네트워크 위치 표시 (다른 플레이어 오브젝트의 경우)
        if (!photonView.IsMine && syncPosition)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(networkPosition, 0.2f);
            Gizmos.DrawLine(transform.position, networkPosition);
        }
    }
}


