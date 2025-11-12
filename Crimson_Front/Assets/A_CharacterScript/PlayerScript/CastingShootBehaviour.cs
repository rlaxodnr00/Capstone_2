using UnityEngine;

/// <summary>
/// 이 Behaviour 를 "Casting" 애니메이션 상태에 붙이면,
/// 진행률(fireMoment)에 도달했을 때 ICharacterSkill.OnSkillShoot() 를 1회 호출한다.
/// (루프 상태면 매 루프마다 호출 가능)
/// </summary>
public class CastingShootBehaviour : StateMachineBehaviour
{/*    [Range(0f, 1f)] public float fireMoment = 0.5f;
    public bool fireEveryLoop = false;

    private bool fired;
    private int  lastLoop;
    private int  stateHashAtEnter;
    private int  lastFireFrame;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        fired = false;
        lastLoop = Mathf.FloorToInt(stateInfo.normalizedTime);
        stateHashAtEnter = stateInfo.fullPathHash;
        lastFireFrame = -1;
        // Debug.Log("[CastingShoot] Enter");
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (stateInfo.fullPathHash != stateHashAtEnter) return;

        float loopT = stateInfo.normalizedTime - Mathf.Floor(stateInfo.normalizedTime);
        int   loopN = Mathf.FloorToInt(stateInfo.normalizedTime);

        if (fireEveryLoop && loopN != lastLoop)
        {
            fired = false;
            lastLoop = loopN;
        }

        if (!fired && loopT >= fireMoment)
        {
            if (Time.frameCount == lastFireFrame) return;
            lastFireFrame = Time.frameCount;

            var skill = animator.GetComponent<ICharacterSkill>();
            if (skill != null) skill.OnSkillShoot();
            // else Debug.LogWarning("[CastingShoot] ICharacterSkill not found");

            fired = true;
        }
    }*/
}
