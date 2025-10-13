using UnityEngine;

/// <summary>
/// Attack(또는 캐스팅) 상태에 붙여서,
/// 상태 진입 시 캐스팅 ON, 종료 시 캐스팅 OFF.
/// </summary>
public class CastingFlagBehaviour : StateMachineBehaviour
{
    public bool setOnEnter = true;  // 상태 진입 시 true
    public bool setOffExit = true;  // 상태 종료 시 false

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (!setOnEnter) return;
        var combat = animator.GetComponent<CharacterCombat>();
        if (combat != null) combat.SetCasting(true);
    }

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (!setOffExit) return;
        var combat = animator.GetComponent<CharacterCombat>();
        if (combat != null) combat.SetCasting(false);
    }
}
