using System.Collections;
using UnityEngine;

public enum ThiefSkillType { ThrowingDagger, AmbushBomb }

public class ThiefSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사/설치 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트
    public WeaponSwap2D weaponSwap;           // (선택) 비주얼 스왑 컴포넌트

    [Header("프리팹")]
    public GameObject daggerPrefab;           // 단검 투사체 프리팹 (DaggerProjectile 포함)
    public GameObject bombPrefab;             // 기습 폭탄 프리팹 (AmbushBomb 포함)
    [Header("스킬 설정")]
    public int basicAttackAPCost = 10; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 100, 250 }; // 스킬별 AP 소모량 (단검, 폭탄 순)
    public float daggerLaunchForce = 20f;     // 단검 투사체의 속도
    public float revertDelay = 0.2f;          // 스킬 비주얼 유지 시간
    public bool invertFacingDirection = false; // true로 설정 시, 캐릭터 방향과 반대로 발사
    public float skillCooldown = 3f;          // 스킬 쿨다운
    public float minFireInterval = 0.1f;      // 연사 방지 최소 간격

    private bool _skillActive;
    private float _lastFireTime;
    private bool _coolingDown;

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;

    private ThiefSkillType _currentSkill = ThiefSkillType.ThrowingDagger;
    public ThiefSkillType CurrentSkill
    {
        get => _currentSkill;
        set => _currentSkill = value;
    }

    private void Awake()
    {
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "투척 단검", "기습 폭탄" };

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
        bool isRanged;
        if (isSkill)
        {
            _currentSkill = (ThiefSkillType)skillIndex;
            isRanged = (_currentSkill == ThiefSkillType.ThrowingDagger);
        }
        else
        {
            isRanged = true; // 기본 공격은 원거리로 처리
        }

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir; // 오른쪽이 +1

        isWaitingForFlow = true;
        AttackFlowManager.Instance.StartFlow(this, transform, isRanged, (angle, power) =>
        {
            // AP 소모
            if (characterAP == null || !characterAP.ConsumeAP(requiredAP)) return;

            // 공격/스킬 실행
            if (isSkill)
            {
                if (_currentSkill == ThiefSkillType.ThrowingDagger)
                    UseThrowingDagger(dirSign, angle, power);
                else if (_currentSkill == ThiefSkillType.AmbushBomb)
                {
                    //UseAmbushBomb(power);
                }
            }
            else // 기본 공격
            {
                // 도적의 기본 공격을 원거리 공격으로 처리
                UseThrowingDagger(dirSign, angle, power, true);
            }

            isWaitingForFlow = false;
            if (skillCooldown > 0f) StartCoroutine(Co_Cooldown(skillCooldown));
        });
    }

    private void UseThrowingDagger(float dirSign, float angleDeg, float power, bool isBasicAttack = false)
    {
        // (선택) 비주얼 스왑
        // weaponSwap?.SwapOnce(SkillVisual.Dagger, revertDelay, this);

        if (daggerPrefab && firePoint)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad) * dirSign, Mathf.Sin(rad));
            Vector2 velocity = dir * (daggerLaunchForce * Mathf.Clamp01(power));

            var go = Instantiate(daggerPrefab, firePoint.position, firePoint.rotation);
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = velocity;
            }
            // 필요 시 DaggerProjectile 컴포넌트를 찾아 추가 로직 수행
        }
    }
/*
    private void UseAmbushBomb(float power)
    {
        // (선택) 비주얼 스왑
        // weaponSwap?.SwapOnce(SkillVisual.Bomb, revertDelay, this);

        if (bombPrefab && firePoint)
        {
            // 땅에 설치하는 느낌으로 firePoint 위치에 생성
            var go = Instantiate(bombPrefab, firePoint.position, Quaternion.identity);

            // (선택) 폭탄에 설치자 정보를 넘겨주어, 설치자는 피해를 입지 않도록 할 수 있습니다.
            var bomb = go.GetComponent<AmbushBomb>(); // AmbushBomb 컴포넌트를 찾습니다.
            if (bomb)
            {
                bomb.SetOwner(gameObject);
            }
        }
    }
*/
    private IEnumerator Co_Cooldown(float seconds)
    {
        _coolingDown = true;
        yield return new WaitForSeconds(seconds);
        _coolingDown = false;
    }
}
