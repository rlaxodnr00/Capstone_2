using UnityEngine;
using Photon.Pun;
using System.Collections;

/// <summary>
/// 턴제 2D 게임용 캐릭터 컨트롤러
/// - 실시간 Transform 동기화 없이 RPC로 명령만 전송
/// - 모든 클라이언트가 같은 애니메이션/이동을 실행
/// - 네트워크 효율적
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class TurnBasedCharacterController : MonoBehaviourPun
{
    [Header("캐릭터 정보")]
    public int characterID; // 캐릭터 고유 ID
    public int ownerActorNumber; // 소유자 ActorNumber
    
    [Header("이동 설정")]
    public float moveSpeed = 3f; // 이동 속도
    public float moveDuration = 0.5f; // 이동 애니메이션 시간
    
    [Header("상태")]
    public bool isMoving = false; // 현재 이동 중인지
    
    private PhotonView pv;
    private SpriteRenderer spriteRenderer;
    private Animator animator; // 있다면
    
    void Awake()
    {
        pv = GetComponent<PhotonView>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
    }
    
    void Start()
    {
        Debug.Log($"[TurnBasedCharacter] 초기화 - ID: {characterID}, Owner: Actor#{ownerActorNumber}, IsMine: {IsMyCharacter()}");
    }
    
    /// <summary>
    /// 내가 조종하는 캐릭터인지 확인
    /// </summary>
    public bool IsMyCharacter()
    {
        return ownerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber;
    }
    
    /// <summary>
    /// 캐릭터를 목표 위치로 이동 (로컬에서 호출)
    /// </summary>
    public void MoveTo(Vector2 targetPosition)
    {
        if (!IsMyCharacter())
        {
            Debug.LogWarning("[TurnBasedCharacter] 내 캐릭터가 아닙니다!");
            return;
        }
        
        if (isMoving)
        {
            Debug.LogWarning("[TurnBasedCharacter] 이미 이동 중입니다!");
            return;
        }
        
        // RPC로 모든 클라이언트에게 이동 명령 전송
        pv.RPC("RPC_MoveTo", RpcTarget.AllBuffered, targetPosition);
    }
    
    /// <summary>
    /// [RPC] 모든 클라이언트에서 실행되는 이동 애니메이션
    /// </summary>
    [PunRPC]
    void RPC_MoveTo(Vector2 targetPosition)
    {
        if (isMoving)
        {
            Debug.LogWarning("[TurnBasedCharacter] 이미 이동 중입니다!");
            return;
        }
        
        StartCoroutine(MoveAnimation(targetPosition));
    }
    
    /// <summary>
    /// 부드러운 이동 애니메이션
    /// </summary>
    private IEnumerator MoveAnimation(Vector2 targetPosition)
    {
        isMoving = true;
        Vector2 startPosition = transform.position;
        float elapsedTime = 0f;
        
        Debug.Log($"[TurnBasedCharacter] 이동 시작: {startPosition} → {targetPosition}");
        
        // 애니메이션 시작 (있다면)
        if (animator != null)
        {
            animator.SetBool("IsMoving", true);
        }
        
        // 부드러운 이동
        while (elapsedTime < moveDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / moveDuration;
            
            // Ease-in-out 곡선 (부드러운 시작과 끝)
            float smoothT = t * t * (3f - 2f * t);
            
            transform.position = Vector2.Lerp(startPosition, targetPosition, smoothT);
            yield return null;
        }
        
        // 최종 위치 정확히 설정
        transform.position = targetPosition;
        
        // 애니메이션 종료
        if (animator != null)
        {
            animator.SetBool("IsMoving", false);
        }
        
        isMoving = false;
        
        Debug.Log($"[TurnBasedCharacter] 이동 완료: {targetPosition}");
    }
    
    /// <summary>
    /// 캐릭터 공격 (예시)
    /// </summary>
    public void AttackTarget(int targetCharacterID)
    {
        if (!IsMyCharacter())
        {
            Debug.LogWarning("[TurnBasedCharacter] 내 캐릭터가 아닙니다!");
            return;
        }
        
        // RPC로 공격 명령 전송
        pv.RPC("RPC_Attack", RpcTarget.AllBuffered, targetCharacterID);
    }
    
    /// <summary>
    /// [RPC] 공격 애니메이션 실행
    /// </summary>
    [PunRPC]
    void RPC_Attack(int targetCharacterID)
    {
        Debug.Log($"[TurnBasedCharacter] {characterID}가 {targetCharacterID}를 공격!");
        
        // 공격 애니메이션 실행
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
        
        // TODO: 대상 캐릭터에게 데미지 전달
    }
    
    /// <summary>
    /// 데미지 받기
    /// </summary>
    public void TakeDamage(int damage)
    {
        if (!IsMyCharacter())
        {
            return; // 소유자만 RPC 호출
        }
        
        pv.RPC("RPC_TakeDamage", RpcTarget.AllBuffered, damage);
    }
    
    /// <summary>
    /// [RPC] 데미지 처리
    /// </summary>
    [PunRPC]
    void RPC_TakeDamage(int damage)
    {
        Debug.Log($"[TurnBasedCharacter] {characterID}가 {damage} 데미지를 받음!");
        
        // 데미지 애니메이션
        if (animator != null)
        {
            animator.SetTrigger("Hit");
        }
        
        // TODO: HP 감소, UI 업데이트 등
    }
    
    /// <summary>
    /// 캐릭터 선택/하이라이트 표시
    /// </summary>
    public void SetSelected(bool selected)
    {
        if (spriteRenderer != null)
        {
            // 예: 선택된 캐릭터는 밝게 표시
            spriteRenderer.color = selected ? Color.white : new Color(0.7f, 0.7f, 0.7f);
        }
    }
    
    /// <summary>
    /// Scene 뷰에서 디버그 정보 표시
    /// </summary>
    private void OnDrawGizmos()
    {
        // 소유자 표시
        if (IsMyCharacter())
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
        else
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
        
        // 캐릭터 ID 표시 (Scene 뷰에서)
#if UNITY_EDITOR
        UnityEditor.Handles.Label(
            (Vector3)transform.position + Vector3.up * 1f,
            $"ID: {characterID}\nOwner: #{ownerActorNumber}"
        );
#endif
    }
}


