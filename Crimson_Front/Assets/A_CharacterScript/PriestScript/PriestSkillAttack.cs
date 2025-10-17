using UnityEngine;
using System.Collections;

public class PriestSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PriestSkillType { Fireball = 0, ChainLightning = 1, TimeWarp = 2 }

    [Header("공통")]
    public Transform firePoint;

    [Header("프로젝트/프리팹")]
    public GameObject holyBoltPrefab;     // 스킬 미선택시 기본탄(옵션)
    public GameObject fireballPrefab;     // 파이어볼(폭발은 프리팹에서 처리)
    public GameObject chainPrefab;        // 체인 라이트닝(체인은 프리팹에서 처리)
    public GameObject timeWarpVFX;        // 시간 왜곡 VFX (원형 파장 등)

    [Header("발사 수치")]
    public float shootForce = 12f;
    public float upwardBias = 0f;
    public float projectileLife = 5f;

    [Header("시간 왜곡(즉시효과)")]
    public float timeWarpRadius = 3f;
    public LayerMask timeWarpTargetLayer;
    public float slowDuration = 1.2f;   // 인터페이스 없을 때 임시 슬로우
    public float slowFactor = 0.5f;     // 속도 50%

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

        if (skillActive)
        {
            Debug.Log($"[Priest] SHOOT {currentSkill}");
            switch (currentSkill)
            {
                case PriestSkillType.Fireball:
                    ShootFireball();
                    break;
                case PriestSkillType.ChainLightning:
                    ShootChain();
                    break;
                case PriestSkillType.TimeWarp:
                    CastTimeWarp();
                    break;
            }
            // 1회성 소비(원하면 유지 가능)
            skillActive = false;
        }
        else
        {
            // 스킬 미선택: 기본탄
            Debug.Log("[Priest] SHOOT Basic");
            ShootBasic();
        }
    }

    public string[] GetSkillNames() => new[] { "파이어볼", "체인 라이트닝", "시간 왜곡" };

    // ===== 기본탄/스킬 구체 동작 =====

    private void ShootBasic()
    {
        if (!holyBoltPrefab) return;
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias);
        SpawnProjectile(holyBoltPrefab, firePoint.position, v);
    }

    private void ShootFireball()
    {
        if (!fireballPrefab) return;
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * (shootForce * 1.0f), upwardBias);
        SpawnProjectile(fireballPrefab, firePoint.position, v);
    }

    private void ShootChain()
    {
        if (!chainPrefab) return;
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * (shootForce * 1.2f), 0f); // 번개는 직선 강조
        SpawnProjectile(chainPrefab, firePoint.position, v);
    }

    // 즉시효과(시전자 중심 AOE) — 프리팹에 실제 시간/턴 로직이 있다면 그 쪽에 위임 권장
    private void CastTimeWarp()
    {
        if (timeWarpVFX) Instantiate(timeWarpVFX, transform.position, Quaternion.identity);

        // 턴 게이지 시스템이 있다면: 대상의 ITimeAffected.ReduceTurn 등을 호출
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, timeWarpRadius, timeWarpTargetLayer);
        foreach (var h in hits)
        {
            // 1) 인터페이스 시도
            var ta = h.GetComponent<MonoBehaviour>() as ITimeAffected;
            if (ta != null)
            {
                ta.ReduceTurn(30f); // 프로젝트 규칙에 맞게 수치 조정
                continue;
            }

            // 2) 인터페이스 없으면 임시 슬로우(물리 이동이 있는 경우)
            var rb = h.attachedRigidbody;
            if (rb) StartCoroutine(TemporarySlow(rb, slowDuration, slowFactor));
        }
    }

    private IEnumerator TemporarySlow(Rigidbody2D rb, float duration, float factor)
    {
        if (!rb) yield break;
        Vector2 v0 = rb.linearVelocity;
        rb.linearVelocity = v0 * factor;
        yield return new WaitForSeconds(duration);
        // 원복은 제어 시스템(패스파인딩/AI)에 따라 다를 수 있어 강제 복구는 생략
    }

    // ===== 공통 스폰 유틸 =====

    private void SpawnProjectile(GameObject prefab, Vector3 position, Vector2 velocity)
    {
        var go = Instantiate(prefab, position, Quaternion.identity);
        go.transform.SetParent(null, true);

        // A) Rigidbody2D 직접 가속
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = velocity;

        // B) (있다면) ArrowProjectile 스타일 컴포넌트의 API 활용
        //    Peasant처럼 Launch/SetLifeTime 패턴을 쓴 프리팹이라면 아래 확장:
        var arrowLike = go.GetComponent<ArrowProjectile>();
        if (arrowLike)
        {
            arrowLike.SetLifeTime(projectileLife);
            arrowLike.Launch(velocity, gameObject);
        }

        if (projectileLife > 0f && !arrowLike)
            Destroy(go, projectileLife);
    }
        public void ToggleBasicAttack()
    {
        // 기본공격 준비 상태로 둠(스킬 비활성)
        skillActive = false;
        Debug.Log("[Skill] Ready BasicAttack");
    }
}

// (선택) 턴 시스템 연결 지점: 프로젝트에 구현되어 있다면 해당 컴포넌트가 이 인터페이스를 구현
public interface ITimeAffected
{
    void ReduceTurn(float amount);
}
