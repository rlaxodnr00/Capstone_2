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

    private void Update()
    {
        // 예시 입력: Q를 눌러 스킬 발사
        if (Input.GetKeyDown(KeyCode.Q))
        {
            // 여기서는 스킬을 바로 사용하도록 구현 (원하면 ToggleSkill → OnSkillShoot 분리 가능)
            _skillActive = true;
            OnSkillShoot();
        }
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "돌진창", "철벽 방패"/*, "파괴의 망치"*/ };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public void ToggleBasicAttack()
    {
        _skillActive = false;
        Debug.Log("[KnightSkill] 기본 공격 준비");
    }

    public void ToggleSkill(int skillIndex)
    {
        // skillIndex가 유효한 범위 내에 있는지 확인
        if (skillIndex < 0 || skillIndex >= System.Enum.GetValues(typeof(KnightSkillType)).Length)
        {
            Debug.LogWarning($"[KnightSkill] 잘못된 스킬 인덱스: {skillIndex}");
            return;
        }

        var nextSkill = (KnightSkillType)skillIndex;

        // 철벽 방패는 즉시 발동형 스킬로 처리
        if (nextSkill == KnightSkillType.IronWall)
        {
            _currentSkill = nextSkill;
            _skillActive = true;
            OnSkillShoot(); // 토글 즉시 스킬 효과 적용
            return;
        }

        // 다른 스킬들은 선택/취소 토글
        if (_skillActive && _currentSkill == nextSkill)
        {
            _skillActive = false; // 같은 스킬 버튼을 다시 누르면 취소
            Debug.Log($"[KnightSkill] {nextSkill} 스킬 준비 취소");
        }
        else
        {
            _currentSkill = nextSkill;
            _skillActive = true;
            Debug.Log($"[KnightSkill] {nextSkill} 스킬 준비");
        }
    }

    #endregion

    /// <summary>
    /// 외부 UI 등에서 스킬 선택할 때 호출.
    /// </summary>
    public void SetSkill(KnightSkillType type) => _currentSkill = type;

    /// <summary>
    /// 스킬을 1회 발사/사용합니다. 스킬 무기 비주얼은 revertDelay 후 자동 원복됩니다.
    /// </summary>
    public void OnSkillShoot()
    {
        if (!_skillActive)
        {
            // 스킬 대기 상태가 아니면 기본 공격으로 간주하고 AP 소모
            Debug.Log("기본 공격 시도");
            if (characterAP != null && !characterAP.ConsumeAP(basicAttackAPCost)) return;
            return;
        }

        int requiredAP = GetSkillAPCost((int)_currentSkill);
        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 '{_currentSkill}' 스킬을 사용할 수 없습니다.");
            _skillActive = false; // AP 부족 시 스킬 준비 상태 해제
            return;
        }

        // 연사/쿨다운 체크
        if (_coolingDown) return;
        if (Time.time - _lastFireTime < minFireInterval) return;
        _lastFireTime = Time.time;

        characterAP?.ConsumeAP(requiredAP);

        // 바라보는 방향에 따라 +1/-1 (오른쪽 +1 가정)
        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir;

        switch (_currentSkill)
        {
            case KnightSkillType.RushingSpear:
                UseSpear(dirSign);
                break;

            case KnightSkillType.IronWall:
                UseIronWall();
                break;

            //case KnightSkillType.DestructionHammer:
            //    UseHammer(dirSign);
            //    break;
        }

        // 스킬 1회 사용 후 기본 상태 복귀
        _skillActive = false;

        // 쿨다운 시작(원하면 스킬별로 다르게도 가능)
        if (skillCooldown > 0f) StartCoroutine(Co_Cooldown(skillCooldown));
    }

    private void UseSpear(float dirSign)
    {
        // (A) 비주얼: 창으로 잠깐 스왑
        weaponSwap?.SwapOnce(SkillVisual.Spear, revertDelay, this);

        // (B) 투사체 생성/발사
        if (spearPrefab && firePoint)
        {
            var go = Instantiate(spearPrefab, firePoint.position, firePoint.rotation);
            var proj = go.GetComponent<SpearProjectile>();
            if (proj != null)
            {
                // x축으로 날아가게 초기 속도 설정
                proj.Launch(new Vector2(dirSign * launchForce, 0f), gameObject);
            }
            else
            {
                // Rigidbody2D만 있는 경우
                var rb = go.GetComponent<Rigidbody2D>();
                if (rb) rb.linearVelocity = new Vector2(dirSign * launchForce, 0f);
            }
        }
    }

    private void UseIronWall()
    {
        // (A) 비주얼: 방패(쉴드) 스왑
        weaponSwap?.SwapOnce(SkillVisual.Shield, revertDelay, this);

        // (B) 방어 버프(예시) — 프로젝트의 Health/버프 시스템에 맞게 교체
        if (health != null)
        {
            // 5초간 50% 피해 감소(예시). 프로젝트에 맞는 방식으로 교체하세요.
            health.ApplyDamageReduction(0.5f, 5f);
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
