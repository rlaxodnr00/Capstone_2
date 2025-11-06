using UnityEngine;
using System.Collections;

public class PriestSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PriestSkillType { Fireball = 0, ChainLightning = 1 }

    [Header("공통")]
    public Transform firePoint;
    public CharacterAP characterAP; // AP 관리 컴포넌트

    [Header("프로젝트/프리팹")]
    public GameObject holyBoltPrefab; // 스킬 미선택시 기본탄(옵션)
    public GameObject fireballPrefab; // 파이어볼(폭발은 프리팹에서 처리)
    public GameObject chainPrefab;    // 체인 라이트닝(체인은 프리팹에서 처리)

    [Header("발사 수치")]
    public int basicAttackAPCost = 30; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 200, 350 }; // 스킬별 AP 소모량 (파이어볼, 체인 라이트닝 순)
    public int[] skillDamages = new int[] { 50, 40 }; // 스킬별 데미지 (파이어볼, 체인 라이트닝 순)
    public float shootForce = 12f;
    public float upwardBias = 0f;
    public float projectileLife = 5f;

    [Header("상태")]
    public PriestSkillType currentSkill = PriestSkillType.Fireball;
    public bool skillActive = false;

    // 중복 발사 안전장치 (PeasantSkillAttack 패턴 호환)
    private float lastFireTime = -999f;
    private const float minFireInterval = 0.08f;

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
    }

    // === UI 버튼/키: 스킬 선택/해제 ===
    public void ToggleSkill(int skillIndex)
    {
        var next = (PriestSkillType)skillIndex;
        if (skillActive && currentSkill == next)
        {
            skillActive = false;
            Debug.Log($"[Priest] Cancel {next}");
        }
        else
        {
            currentSkill = next;
            skillActive = true;
            Debug.Log($"[Priest] Ready {next}");
        }
    }

    // === CastingShootBehaviour에서 애니 타이밍에 호출 ===
    public void OnSkillShoot()
    {
        if (Time.time - lastFireTime < minFireInterval) return;
        lastFireTime = Time.time;

        if (!firePoint)
        {
            Debug.LogWarning("[Priest] firePoint is null!");
            return;
        }

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        if (skillActive)
        {
            int requiredAP = GetSkillAPCost((int)currentSkill);
            if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
            {
                Debug.Log($"AP가 부족하여 '{currentSkill}' 스킬을 사용할 수 없습니다.");
                // 1회성 소비 취소
                // skillActive = false; // AP 부족 시 스킬 준비 상태를 유지할지 결정
                return;
            }

            Debug.Log($"[Priest] SHOOT {currentSkill}");
            
            // Fireball, ChainLightning은 조준 UI 사용 가능
            if (AimAndPowerUI.Active)
            {
                switch (currentSkill)
                {
                    case PriestSkillType.Fireball:
                        ApplyManualAimFireball(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dirSign);
                        break;
                    case PriestSkillType.ChainLightning:
                        ApplyManualAimChain(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dirSign);
                        break;
                }
                AimAndPowerUI.Close();
            }
            else
            {
                switch (currentSkill)
                {
                    case PriestSkillType.Fireball:
                        ShootFireball();
                        break;
                    case PriestSkillType.ChainLightning:
                        ShootChain();
                        break;
                }
            }
            // AP 소모
            characterAP?.ConsumeAP(requiredAP);

            // 1회성 소비(원하면 유지 가능)
            skillActive = false;
        }
        else
        {
            // 스킬 미선택: 기본탄
            Debug.Log("[Priest] SHOOT Basic");
            if (AimAndPowerUI.Active)
            {
                // 기본 공격도 AP를 소모하도록 ConsumeAP 호출
                if (characterAP == null || !characterAP.ConsumeAP(basicAttackAPCost)) return;

                ApplyManualAimBasic(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dirSign);
                AimAndPowerUI.Close();
            }
            else
            {
                // 기본 공격도 AP를 소모하도록 ConsumeAP 호출
                if (characterAP == null || !characterAP.ConsumeAP(basicAttackAPCost)) return;
                ShootBasic();
            }
        }
    }

    public string[] GetSkillNames() => new[] { "파이어볼", "체인 라이트닝" };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    // ===== 기본탄/스킬 구체 동작 =====

    private void ShootBasic()
    {
        if (!holyBoltPrefab) return;
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias); 
        SpawnProjectile(holyBoltPrefab, firePoint.position, v, 15); // 기본 공격 데미지 15
    }

    private void ShootFireball()
    {
        if (!fireballPrefab) return; 
        float dir = (transform.localScale.x < 0) ? 1f : -1f; 
        Vector2 v = new Vector2(dir * (shootForce * 1.0f), upwardBias); 
        SpawnProjectile(fireballPrefab, firePoint.position, v, skillDamages[0]); // 파이어볼 데미지
    }

    private void ShootChain()
    {
        if (!chainPrefab) return;
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * (shootForce * 1.2f), 0f); // 번개는 직선 강조
        SpawnProjectile(chainPrefab, firePoint.position, v, skillDamages[1]); // 체인 라이트닝 데미지
    }

    // ====== ⬇ 수동 각도/파워 적용 헬퍼 (PeasantSkillAttack과 유사) ======

    private void ApplyManualAimBasic(float angleDeg, float power, float dirSign)
    {
        if (!holyBoltPrefab) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
        SpawnProjectile(holyBoltPrefab, firePoint.position, v, 15); // 기본 공격 데미지 15
    }

    private void ApplyManualAimFireball(float angleDeg, float power, float dirSign)
    {
        if (!fireballPrefab) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.0f * Mathf.Clamp01(power));
        SpawnProjectile(fireballPrefab, firePoint.position, v, skillDamages[0]); // 파이어볼 데미지
    }

    private void ApplyManualAimChain(float angleDeg, float power, float dirSign)
    {
        if (!chainPrefab) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.2f * Mathf.Clamp01(power));
        SpawnProjectile(chainPrefab, firePoint.position, v, skillDamages[1]); // 체인 라이트닝 데미지
    }

    private Vector2 DirFromAngle(float angleDeg, float dirSign)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * Mathf.Sign(dirSign), Mathf.Sin(rad));
    }

    // ===== 공통 스폰 유틸 =====

    private void SpawnProjectile(GameObject prefab, Vector3 position, Vector2 velocity, int damage)
    {
        var go = Instantiate(prefab, position, Quaternion.identity);
        go.transform.SetParent(null, true);

        // HolyProjectile 컴포넌트를 찾아 Launch 함수 호출
        var holyProjectile = go.GetComponent<HolyProjectile>();
        if (holyProjectile != null)
        {
            holyProjectile.lifeTime = this.projectileLife; // 발사체의 수명 설정
            holyProjectile.damage = damage; // 데미지 설정
            holyProjectile.Launch(velocity, this.gameObject); // 발사! (owner 정보 추가)
        }
        else
        {
            // HolyProjectile이 없는 경우, 기존처럼 Rigidbody2D로 직접 제어
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb) rb.linearVelocity = velocity;
            if (projectileLife > 0f) Destroy(go, projectileLife);
        }
    }
        public void ToggleBasicAttack()
    {
        // 기본공격 준비 상태로 둠(스킬 비활성)
        skillActive = false;
        Debug.Log("[Skill] Ready BasicAttack");
    }
}
