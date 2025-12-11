using UnityEngine;
using System.Collections;
using Photon.Pun;

// 미사용 수정 안함

[RequireComponent(typeof(CharacterCombat))]
[RequireComponent(typeof(CharacterAnimation))]
public class PriestBasicAttack : MonoBehaviour
{
    [Header("Cast -> Attack Flow")]
    public bool useAnimationEvent = true; // true: 캐스팅 애니 종료 이벤트에서 OnCastingComplete 호출
    public float castTime = 0.5f;        // useAnimationEvent == false 일 때만 사용

    [Header("Attack Hit")]
    public float attackRange = 1.1f;
    public int damage = 18;
    public LayerMask targetLayer;
    public Vector2 hitOffset = new Vector2(0.6f, 0f); // 캐릭터 앞쪽 오프셋

    CharacterCombat combat;
    CharacterAnimation anim;
    PhotonView pv;
    Coroutine castCoroutine;

    void Awake()
    {
        combat = GetComponent<CharacterCombat>();
        anim = GetComponent<CharacterAnimation>();
        pv = GetComponent<PhotonView>();
    }

    // PlayerAttackInput(또는 애니 State 진입)에서 호출: 캐스팅 시작
    public void StartBasicCast()
    {
        if (castCoroutine != null) StopCoroutine(castCoroutine);
        castCoroutine = StartCoroutine(CastFlow());
    }

    IEnumerator CastFlow()
    {
        // 캐스팅 상태 on (이동/행동 차단)
        combat.SetCasting(true);
        anim.SetCastingFlag(true);

        if (useAnimationEvent)
        {
            // 애니 이벤트로 OnCastingComplete가 호출되도록 애니메이터에 설정하세요.
            yield break;
        }
        else
        {
            yield return new WaitForSeconds(castTime);
            OnCastingComplete();
        }
    }

    // 애니메이션 이벤트(캐스팅 애니 종료)에 연결하세요.
    public void OnCastingComplete()
    {
        if (!IsMyTurn())
        {
            combat.CancelCasting();
            castCoroutine = null;
            return;
        }
        // Attack 애니메이션 재생 트리거
        anim.SetAttack();

        // 일반적으로 타격 판정은 Attack 애니메이션 중간에 애니 이벤트로 OnAttackHit 호출 권장
        // 간단하게 즉시 적중시키려면 아래 주석 제거:
        // OnAttackHit();
    }

    // 애니메이션 이벤트(Attack 히트 프레임)에 연결하세요.
    public void OnAttackHit()
    {
        if (!IsMyTurn()) return;

        Vector3 center = transform.position + new Vector3(
            (transform.localScale.x < 0 ? -hitOffset.x : hitOffset.x), hitOffset.y, 0f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(center, attackRange, targetLayer);

        foreach (var c in hits)
        {
            var enemyCombat = c.GetComponent<CharacterCombat>();
            if (enemyCombat != null)
            {
                //enemyCombat.TakeDamage(damage);
                continue;
            }

            var enemyHealth = c.GetComponent<CharacterHealth>();
            if (enemyHealth != null)
            {
                enemyHealth.ApplyDamage(damage);
            }
        }
    }

    // 애니메이션 이벤트(Attack 종료 프레임)에 연결하세요.
    public void OnAttackEnd()
    {
        if (!IsMyTurn())
        {
            castCoroutine = null;
            return;
        }
        // 캐스팅 상태 해제 -> 이동/입력 허용
        combat.SetCasting(false);
        anim.SetCastingFlag(false);

        castCoroutine = null;
    }

    private bool IsMyTurn()
    {
        if (combat != null) return combat.IsCurrentTurnOwner();
        if (TurnManager.Instance == null || pv == null) return true;
        return TurnManager.Instance.IsCurrentTurn(pv);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 center = transform.position + new Vector3(
            (transform.localScale.x < 0 ? -hitOffset.x : hitOffset.x), hitOffset.y, 0f);
        Gizmos.DrawWireSphere(center, attackRange);
    }
}
