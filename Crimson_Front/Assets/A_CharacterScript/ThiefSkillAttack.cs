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

    private void Update()
    {
        // 예시 입력: Q를 눌러 스킬 발사
        if (Input.GetKeyDown(KeyCode.Q))
        {
            _skillActive = true;
            OnSkillShoot();
        }
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "투척 단검", "기습 폭탄" };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public void ToggleBasicAttack()
    {
        _skillActive = false;
        Debug.Log("[ThiefSkill] 기본 공격 준비");
    }

    public void ToggleSkill(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= System.Enum.GetValues(typeof(ThiefSkillType)).Length)
        {
            Debug.LogWarning($"[ThiefSkill] 잘못된 스킬 인덱스: {skillIndex}");
            return;
        }

        var nextSkill = (ThiefSkillType)skillIndex;

        if (_skillActive && _currentSkill == nextSkill)
        {
            _skillActive = false;
            Debug.Log($"[ThiefSkill] {nextSkill} 스킬 준비 취소");
        }
        else
        {
            _currentSkill = nextSkill;
            _skillActive = true;
            Debug.Log($"[ThiefSkill] {nextSkill} 스킬 준비");
        }
    }

    #endregion

    public void OnSkillShoot()
    {
        if (!_skillActive)
        {
            // 스킬이 활성화되지 않았으면 기본 공격으로 간주하고 AP 소모
            Debug.Log("기본 공격 시도");
            if (characterAP != null && !characterAP.ConsumeAP(basicAttackAPCost)) return;
            return; // 기본 공격은 별도 애니메이션/로직을 따르므로 여기서는 AP 소모만 처리
        }

        int requiredAP = GetSkillAPCost((int)_currentSkill);
        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 '{_currentSkill}' 스킬을 사용할 수 없습니다.");
            _skillActive = false; // AP 부족 시 스킬 준비 상태 해제
            return;
        }

        if (_coolingDown || Time.time - _lastFireTime < minFireInterval) return;

        _lastFireTime = Time.time;

        characterAP?.ConsumeAP(requiredAP);

        // 프로젝트 규칙 통일: localScale.x < 0 이 오른쪽을 바라보는 것
        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir; // 오른쪽이 +1

        switch (_currentSkill)
        {
            case ThiefSkillType.ThrowingDagger:
                UseThrowingDagger(dirSign);
                break;

            case ThiefSkillType.AmbushBomb:
                //UseAmbushBomb();
                break;
        }

        _skillActive = false;
        if (skillCooldown > 0f) StartCoroutine(Co_Cooldown(skillCooldown));
    }

    private void UseThrowingDagger(float dirSign)
    {
        // (선택) 비주얼 스왑
        // weaponSwap?.SwapOnce(SkillVisual.Dagger, revertDelay, this);

        if (daggerPrefab && firePoint)
        {
            var go = Instantiate(daggerPrefab, firePoint.position, firePoint.rotation);
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(dirSign * daggerLaunchForce, 0f);
            }
            // 필요 시 DaggerProjectile 컴포넌트를 찾아 추가 로직 수행
        }
    }
/*
오류 떠서 임시로 주석처리 119번째줄도 같이  
    private void UseAmbushBomb()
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
