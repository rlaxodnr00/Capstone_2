using UnityEngine;

public class AttackShootBehaviour : StateMachineBehaviour
{/*
    // 공격 애니메이션 도중 총알을 발사할 시점을 0~1 사이의 normalizedTime 비율로 지정
    [Range(0f,1f)] public float fireMoment = 0.5f;

    // true이면 애니메이션이 반복(loop)될 때마다 계속 발사 가능
    public bool fireEveryLoop = false;

    // 내부 상태 관리용 변수들
    private bool fired;            // 이번 루프에서 발사가 이미 이루어졌는지 여부
    private int  lastLoop;         // 마지막으로 확인한 애니메이션 루프 인덱스
    private int  stateHashAtEnter; // 상태 진입 시 애니메이션 상태 해시 (다른 상태로 바뀌면 무효화)
    private int  lastFireFrame;    // 마지막으로 발사한 프레임 (중복 발사 방지용)

    // 애니메이션 상태 진입 시 1회 호출
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        fired = false;  // 아직 발사하지 않음
        lastLoop = Mathf.FloorToInt(stateInfo.normalizedTime);  // 현재 루프 인덱스 기록
        stateHashAtEnter = stateInfo.fullPathHash;              // 현재 상태의 고유 해시값 저장
        lastFireFrame = -1;                                     // 발사 프레임 초기화

        Debug.Log("[ASB] OnStateEnter Attack");
    }

    // 애니메이션이 실행 중일 때 매 프레임마다 호출
    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        // 상태가 바뀌면 (다른 애니메이션으로 전환되면) 더 이상 처리하지 않음
        if (stateInfo.fullPathHash != stateHashAtEnter) return;

        // 현재 루프 내에서의 진행도 (0~1 사이)
        float loopT = stateInfo.normalizedTime - Mathf.Floor(stateInfo.normalizedTime);
        // 현재 몇 번째 루프인지 정수로 계산
        int   loopN = Mathf.FloorToInt(stateInfo.normalizedTime);

        // fireEveryLoop가 true이고, 루프가 넘어가면 다시 발사 가능하도록 초기화
        if (fireEveryLoop && loopN != lastLoop) 
        { 
            fired = false; 
            lastLoop = loopN; 
        }

        // 아직 발사하지 않았고, 현재 진행도가 지정된 발사 시점 이상일 때
        if (!fired && loopT >= fireMoment)
        {
            // 같은 프레임에서 중복 발사 방지
            if (Time.frameCount == lastFireFrame) return;
            lastFireFrame = Time.frameCount;

            // ICharacterSkill 인터페이스를 가진 컴포넌트를 찾아서 발사 이벤트 호출
            var skill = animator.GetComponent<ICharacterSkill>();
            if (skill != null)
            {
                Debug.Log("[ASB] FireMoment reached → OnSkillShoot()");
                skill.OnSkillShoot();  // 실제 발사 동작 실행
            }
            else
            {
                Debug.LogWarning("[ASB] ICharacterSkill not found on character!");
            }

            // 이번 루프에서 발사 완료 표시
            fired = true;
        }
    }
    // 이 스크립트는 새로운 공격 시스템에서 더 이상 사용되지 않습니다.
    // 컴파일 오류를 방지하기 위해 내용은 비워둡니다.
    */
}
