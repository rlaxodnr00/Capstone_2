using UnityEngine;
using Photon.Pun;

/// <summary>
/// Rigidbody를 네트워크로 동기화하는 스크립트
/// PhotonView의 Observed Component로 등록해야 합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class NetworkRigidbodySync : MonoBehaviourPun, IPunObservable
{
    [Header("동기화 설정")]
    [Tooltip("위치 동기화")]
    public bool syncPosition = true;
    
    [Tooltip("회전 동기화")]
    public bool syncRotation = true;
    
    [Tooltip("속도 동기화")]
    public bool syncVelocity = true;
    
    [Tooltip("각속도 동기화")]
    public bool syncAngularVelocity = true;
    
    [Header("보간 설정")]
    [Tooltip("위치 보간 강도 (0~1)")]
    [Range(0f, 1f)]
    public float positionLerpFactor = 0.1f;
    
    [Tooltip("회전 보간 강도 (0~1)")]
    [Range(0f, 1f)]
    public float rotationLerpFactor = 0.1f;
    
    // 컴포넌트
    private Rigidbody rb;
    
    // 네트워크로 받은 값
    private Vector3 networkPosition;
    private Quaternion networkRotation;
    private Vector3 networkVelocity;
    private Vector3 networkAngularVelocity;
    
    // 초기화
    private bool isInitialized = false;
    
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }
    
    void Start()
    {
        networkPosition = transform.position;
        networkRotation = transform.rotation;
        networkVelocity = Vector3.zero;
        networkAngularVelocity = Vector3.zero;
        isInitialized = true;
        
        // 다른 플레이어 오브젝트는 kinematic으로 설정
        if (!photonView.IsMine)
        {
            rb.isKinematic = true;
        }
    }
    
    void FixedUpdate()
    {
        if (!isInitialized) return;
        
        // 내 오브젝트가 아니면 네트워크 값으로 동기화
        if (!photonView.IsMine)
        {
            if (syncPosition)
            {
                rb.position = Vector3.Lerp(rb.position, networkPosition, positionLerpFactor);
            }
            
            if (syncRotation)
            {
                rb.rotation = Quaternion.Lerp(rb.rotation, networkRotation, rotationLerpFactor);
            }
            
            if (syncVelocity)
            {
                rb.linearVelocity = networkVelocity;
            }
            
            if (syncAngularVelocity)
            {
                rb.angularVelocity = networkAngularVelocity;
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
                stream.SendNext(rb.position);
            }
            
            if (syncRotation)
            {
                stream.SendNext(rb.rotation);
            }
            
            if (syncVelocity)
            {
                stream.SendNext(rb.linearVelocity);
            }
            
            if (syncAngularVelocity)
            {
                stream.SendNext(rb.angularVelocity);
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
            
            if (syncVelocity)
            {
                networkVelocity = (Vector3)stream.ReceiveNext();
            }
            
            if (syncAngularVelocity)
            {
                networkAngularVelocity = (Vector3)stream.ReceiveNext();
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
        if (rb == null) return;
        
        // 네트워크 위치 표시 (다른 플레이어 오브젝트의 경우)
        if (!photonView.IsMine && syncPosition)
        {
            // 현재 위치 → 네트워크 위치 선
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(networkPosition, 0.3f);
            Gizmos.DrawLine(rb.position, networkPosition);
            
            // 속도 방향 표시
            if (syncVelocity && networkVelocity.magnitude > 0.1f)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawRay(networkPosition, networkVelocity.normalized);
            }
        }
    }
}


