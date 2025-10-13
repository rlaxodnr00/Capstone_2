// CastingAutoAttackBehaviour.cs
using UnityEngine;

/// <summary>
/// "Casting" 상태에 붙이면:
/// - 상태 진행률이 exitMoment(기본 0.95)에 도달하면 Attack 트리거를 건다.
/// - 루프 클립이어도 작동.
/// - 전이는 (1) Attack 트리거 전이이거나 (2) Exit Time 전이 둘 중 하나로 구성하면 된다.
/// </summary>
public class CastingAutoAttackBehaviour : StateMachineBehaviour
{
    [Tooltip("Casting 진행률이 이 값(0~1)에 도달하면 Attack 트리거를 건다")]
    [Range(0f, 1f)] public float exitMoment = 0.95f;

    [Tooltip("Attack 트리거 파라미터 이름")]
    public string attackTriggerName = "Attack";

    private bool issued;
    private int stateHashAtEnter;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        issued = false;
        stateHashAtEnter = stateInfo.fullPathHash;
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (stateInfo.fullPathHash != stateHashAtEnter) return;

        // 현재 루프 내 진행률 (0~1)
        float loopT = stateInfo.normalizedTime - Mathf.Floor(stateInfo.normalizedTime);

        if (!issued && loopT >= exitMoment)
        {
            issued = true;
            if (!string.IsNullOrEmpty(attackTriggerName))
            {
                // 중복 방지용 Reset 후 Set
                animator.ResetTrigger(attackTriggerName);
                animator.SetTrigger(attackTriggerName);
                // Debug.Log("[CastingAutoAttack] Attack trigger issued");
            }
        }
    }

    // 참고: OnStateExit은 루프 클립이면 안 불릴 수 있으므로 여기선 사용 안 함
}
