// Assets/Shared/Input/CommonAttackInput.cs
using UnityEngine;
using UnityEngine.EventSystems;
using Photon.Pun;

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CharacterCombat))]
public class CommonAttackInput : MonoBehaviour
{
    [Header("원/근거리 판정")]
    public float rangedThreshold = 3.0f;

    [Header("발사 위치(FirePoint) 자동 탐색")]
    public Transform firePoint;

    Animator anim;
    CharacterCombat combat;
    CharacterAP characterAP;
    private PhotonView pv;

    void Awake()
    {
        anim = GetComponent<Animator>();
        combat = GetComponent<CharacterCombat>();
        characterAP = GetComponent<CharacterAP>();

        pv = GetComponent<PhotonView>();

        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
    }

    void Update()
    {
        // AP가 0 이하면 공격 입력 자체를 무시
        if (characterAP != null && characterAP.CurrentAP <= 0) return;
        // 자신의 캐릭터가 아니면 무시
        if (pv != null && !pv.IsMine) return;


        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        // [문제 2 해결] 자신의 턴일 때만 공격 가능
        if (NetworkTestTurnManager.Instance != null && !NetworkTestTurnManager.Instance.IsMyTurn())
            return;

        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Q))
        {
            // 좌/우 방향(+1 오른쪽, -1 왼쪽) — 프로젝트 규칙 유지
            float facing = (transform.localScale.x < 0) ? 1f : -1f;

            // 원/근거리 판정(마우스 거리)
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            mouseWorld.z = 0f;
            float dist = Vector2.Distance(transform.position, mouseWorld);
            bool isRanged = dist >= rangedThreshold;

            if (isRanged && AimAndPowerUI.Instance != null && firePoint != null)
            {
                // 💡 여기선 캐스팅 트리거를 걸지 않는다 (조절 중 발사 방지)
                AimAndPowerUI.Instance.StartAngle(
                    firePoint,
                    facing,
                    anim,
                    combat,
                    45f
                );
            }
            else
            {
                // 근거리: 즉시 캐스팅 시작 → OnSkillShoot 에서 기본 로직
                // [수정] AimAndPowerUI 대신 AttackFlowManager를 직접 호출하여 파워 게이지만 사용
                if (AttackFlowManager.Instance != null)
                {
                    // ICharacterSkill 인터페이스를 가진 컴포넌트를 찾습니다.
                    var skill = GetComponent<ICharacterSkill>();
                    if (skill != null)
                    {
                        // [추가] 미니게임 시작 전에 AP 검사
                        int requiredAP = skill.GetBasicAttackAPCost();
                        if (characterAP == null || !characterAP.HasEnoughAP(requiredAP))
                        {
                            // AP 부족 시 아무런 반응 없이 종료
                            return;
                        }
                        
                        // 근접 공격이므로 isRanged를 false로 설정하고, 완료 콜백에서 기본 공격을 실행합니다.
                        AttackFlowManager.Instance.StartFlow(skill, transform, false, 
                            (angle, power) => { 
                                if (characterAP != null && characterAP.ConsumeAP(requiredAP))
                                {
                                    skill?.ExecuteBasicAttack(); 
                                }
                            },
                            characterAP, requiredAP); // [추가] AP 체크를 위한 정보 전달
                    }
                }
            }
        }
    }

}
