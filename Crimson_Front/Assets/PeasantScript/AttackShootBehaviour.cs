using UnityEngine;

/// <summary>
/// Attack 애니메이션 상태 재생 중 "특정 진행도"에 OnShoot()을 호출하여 화살 발사.
/// 애니메이션 이벤트가 없어도 동작합니다.
/// </summary>
public class AttackShootBehaviour : StateMachineBehaviour
{
    [Header("발사 타이밍(0~1)")]
    [Tooltip("애니메이션 진행도(0~1) 중 발사할 지점. 0=시작, 1=끝")]
    [Range(0f, 1f)] public float fireMoment = 0.5f;

    [Header("루프 애니 설정(일반 Attack은 비루프)")]
    [Tooltip("루프형 클립에서 매 루프마다 발사할지 여부")]
    public bool fireEveryLoop = false;

    // 내부 상태
    private bool firedThisState;  // 비루프/루프 공용: 현재(또는 이번 루프) 발사 여부
    private int  lastLoopCount;   // 루프 횟수 추적

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        firedThisState = false;
        lastLoopCount  = Mathf.FloorToInt(stateInfo.normalizedTime); // 보통 0
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        // 현재 루프 내 진행도(0~1)
        float loopT = stateInfo.normalizedTime - Mathf.Floor(stateInfo.normalizedTime);
        int   loopN = Mathf.FloorToInt(stateInfo.normalizedTime);

        // 루프형 클립이면 새 루프 시작 시 발사 플래그 초기화
        if (fireEveryLoop && loopN != lastLoopCount)
        {
            firedThisState = false;
            lastLoopCount  = loopN;
        }

        // 아직 발사 전이고, 지정 지점을 지났다면 발사
        if (!firedThisState && loopT >= fireMoment)
        {
            var attack = animator.GetComponent<PeasantAttack>();
            if (attack != null)
            {
                attack.OnShoot();
            }
            firedThisState = true; // 중복 발사 방지
        }
    }
}
