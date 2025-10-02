using UnityEngine;

public class AttackShootBehaviour : StateMachineBehaviour
{
    [Range(0f,1f)] public float fireMoment = 0.5f;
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
        Debug.Log("[ASB] OnStateEnter Attack");
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (stateInfo.fullPathHash != stateHashAtEnter) return;

        float loopT = stateInfo.normalizedTime - Mathf.Floor(stateInfo.normalizedTime);
        int   loopN = Mathf.FloorToInt(stateInfo.normalizedTime);

        if (fireEveryLoop && loopN != lastLoop) { fired = false; lastLoop = loopN; }

        if (!fired && loopT >= fireMoment)
        {
            if (Time.frameCount == lastFireFrame) return;
            lastFireFrame = Time.frameCount;

            var skill = animator.GetComponent<ICharacterSkill>();
            if (skill != null)
            {
                Debug.Log("[ASB] FireMoment reached → OnSkillShoot()");
                skill.OnSkillShoot();
            }
            else
            {
                Debug.LogWarning("[ASB] ICharacterSkill not found on character!");
            }
            fired = true;
        }
    }
}
