using System.Collections;
using UnityEngine;

/// <summary>
/// 기사 스킬 컨트롤러(예시):
/// - ToggleSkill() 등으로 스킬을 대기 상태로 만들고,
/// - OnSkillShoot()에서 1회 발사/사용 후 자동으로 기본 상태 복귀.
/// - 스킬 사용 시 WeaponSwap2D로 무기 비주얼을 잠깐 교체했다가 revertDelay 후 자동 복귀.
/// </summary>
public enum KnightSkillType { RushingSpear, IronWall/*, DestructionHammer*/ }

public class KnightSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트
    public WeaponSwap2D weaponSwap;           // 비주얼 스왑 컴포넌트
    public CharacterHealth health;            // (선택) IronWall 등 방어 스킬에 사용

    [Header("프리팹")]
    public GameObject spearPrefab;            // 창 투사체 프리팹 (SpearProjectile 포함)
    //public GameObject hammerPrefab;           // 해머 투사체 프리팹 (HammerProjectile/HammerProjectileOwnerSafe 포함)

    [Header("스킬 설정")]
    public int basicAttackAPCost = 15; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 150, 200 }; // 스킬별 AP 소모량 (돌진창, 철벽 순)
    public float launchForce = 15f;           // 투사체의 기본 속도 (x축)
    public float revertDelay = 0.25f;         // 스킬 무기 비주얼 유지 시간(원복 전 지연)
    public bool invertFacingDirection = false; // true로 설정 시, 캐릭터 방향과 반대로 발사
    public float skillCooldown = 5f;          // 스킬 쿨다운(예시)
    public float minFireInterval = 0.1f;      // 연사 방지 최소 간격

    private bool _skillActive;                // 스킬 대기 상태 여부 (ICharacterSkill 호환을 위해 public으로 변경 가능)
    private float _lastFireTime;              // 마지막 발사 시각
    private bool _coolingDown;                // 쿨다운 중 여부

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;

    private KnightSkillType _currentSkill = KnightSkillType.RushingSpear;
    public KnightSkillType CurrentSkill
    {
        get => _currentSkill;
        set => _currentSkill = value;
    }

    private void Awake()
    {
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "돌진창", "철벽 방패"/*, "파괴의 망치"*/ };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public void ExecuteBasicAttack()
    {
        PerformAttack(false, 0);
    }

    public void ExecuteSkill(int skillIndex)
    {
        PerformAttack(true, skillIndex);
    }

    #endregion

    private void PerformAttack(bool isSkill, int skillIndex)
    {
        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

        // 연사/쿨다운 체크
        if (_coolingDown || Time.time - _lastFireTime < minFireInterval) return;

        int requiredAP;
        if (isSkill)
        {
            requiredAP = GetSkillAPCost(skillIndex);
        }
        else
        {
            requiredAP = basicAttackAPCost;
        }

        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 공격할 수 없습니다.");
            return;
        }

        _lastFireTime = Time.time;

        // 공격 종류 결정
        // 기본 공격과 돌진창은 원거리, 철벽 방패는 근거리로 처리합니다.
        bool isRanged;
        if (isSkill)
        {
            _currentSkill = (KnightSkillType)skillIndex;
            isRanged = (_currentSkill == KnightSkillType.RushingSpear);
        }
        else
        {
            isRanged = true; // 기본 공격은 원거리로 처리
        }

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir;

        isWaitingForFlow = true;
        AttackFlowManager.Instance.StartFlow(this, transform, isRanged, (angle, power) =>
        {
            // AP 소모
            if (characterAP == null || !characterAP.ConsumeAP(requiredAP)) return;

            // 공격/스킬 실행
            if (isSkill)
            {
                if (_currentSkill == KnightSkillType.RushingSpear)
                    UseSpear(dirSign, angle, power);
                else if (_currentSkill == KnightSkillType.IronWall)
                    UseIronWall(power); // 파워 값으로 효과 조절 가능
            }
            else // 기본 공격
            {
                // 기사의 기본 공격을 원거리 공격으로 처리합니다.
                UseSpear(dirSign, angle, power, true);
            }

            isWaitingForFlow = false;
            if (skillCooldown > 0f) StartCoroutine(Co_Cooldown(skillCooldown));
        });
    }

    private void UseSpear(float dirSign, float angleDeg, float power, bool isBasicAttack = false)
    {
        // (A) 비주얼: 창으로 잠깐 스왑
        weaponSwap?.SwapOnce(SkillVisual.Spear, revertDelay, this);

        // (B) 투사체 생성/발사
        if (spearPrefab && firePoint)
        {
            // 원거리 공격은 각도/파워를, 기본 공격은 고정 값 사용
            Vector2 velocity;
            if (!isBasicAttack)
            {
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad) * dirSign, Mathf.Sin(rad));
                velocity = dir * (launchForce * Mathf.Clamp01(power));
            }
            else
            {
                velocity = new Vector2(dirSign * launchForce, 0f);
            }

            var go = Instantiate(spearPrefab, firePoint.position, firePoint.rotation);
            var proj = go.GetComponent<SpearProjectile>();
            if (proj != null) proj.Launch(velocity, gameObject);
        }
    }

    // 파워 값에 따라 버프 지속시간이나 효과가 달라지도록 수정 가능
    private void UseIronWall(float power)
    {
        // (A) 비주얼: 방패(쉴드) 스왑
        weaponSwap?.SwapOnce(SkillVisual.Shield, revertDelay, this);

        // (B) 방어 버프(예시) — 프로젝트의 Health/버프 시스템에 맞게 교체
        if (health != null)
        {
            float duration = Mathf.Lerp(3f, 8f, power); // 파워에 따라 3~8초 지속
            float reduction = Mathf.Lerp(0.3f, 0.7f, power); // 파워에 따라 30%~70% 피해 감소
            health.ApplyDamageReduction(reduction, duration);
        }
    }

    //private void UseHammer(float dirSign)
    //{
    //    // (A) 비주얼: 해머 스왑
    //    weaponSwap?.SwapOnce(SkillVisual.Hammer, revertDelay, this);

    //    // (B) 투사체 생성/발사(포물선 느낌)
    //    if (hammerPrefab && firePoint)
    //    {
    //        var go = Instantiate(hammerPrefab, firePoint.position, Quaternion.identity);
    //        var rb = go.GetComponent<Rigidbody2D>();
    //        if (rb)
    //        {
    //            rb.linearVelocity = new Vector2(dirSign * launchForce * 0.7f, 5f);
    //        }

    //        // (선택) 소유자 주입(자기 자신 피해 무시 등)
    //        var safe = go.GetComponent<HammerProjectileOwnerSafe>();
    //        if (safe) safe.Init(gameObject);
    //    }
    //}

    private IEnumerator Co_Cooldown(float seconds)
    {
        _coolingDown = true;
        yield return new WaitForSeconds(seconds);
        _coolingDown = false;
    }
}
