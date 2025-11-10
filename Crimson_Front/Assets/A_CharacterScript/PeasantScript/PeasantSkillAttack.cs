using UnityEngine;
using System.Collections;

public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    // 멀티샷 패턴 (현재는 Parallel만 사용 중)
    public enum MultiMode { Parallel, Fan, Burst }

    [Header("공통")]
    public GameObject arrowPrefab;
    public Transform firePoint;
    public CharacterAP characterAP; // AP 관리 컴포넌트

    [Header("수치")]
    public float shootForce = 12f;
    public int basicAttackAPCost = 20; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 180, 300 }; // 스킬별 AP 소모량 (다발 화살, 저격 화살 순)
    public float upwardBias = 2f;
    public float arrowLife  = 5f;

    [Header("상태")]
    public PeasantSkillType currentSkill = PeasantSkillType.MultiShot;
    public bool skillActive = false;

    // 중복 발사 안전장치(애니 재평가 등)
    private float lastFireTime = -999f;
    private const float minFireInterval = 0.08f;

    // ⬇ 멀티샷 상세 설정
    [Header("다발 화살 설정")]
    public MultiMode multiMode = MultiMode.Fan;
    [Tooltip("Fan 퍼짐 각도(도) / Burst 좌우 변주 각도(도)")]
    public float multiSpreadDeg = 15f;
    [Tooltip("Parallel 모드에서 시작 Y 오프셋(라인 간격)")]
    public float laneOffsetY = 0.25f;
    [Tooltip("Burst 모드에서 발사 간 딜레이(초)")]
    public float burstDelay = 0.08f;

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
    }

    // === UI 버튼: 스킬 선택/취소 토글 ===
    public void ToggleSkill(int skillIndex)
    {
        var next = (PeasantSkillType)skillIndex;
        if (skillActive && currentSkill == next)
        {
            skillActive = false;
            Debug.Log($"[Skill] Cancel {next}");
        }
        else
        {
            currentSkill = next;
            skillActive = true;
            Debug.Log($"[Skill] Ready {next}");
        }
    }

    // === 애니메이션 타이밍에서 실제 발사 ===
    public void OnSkillShoot()
    {
        if (Time.time - lastFireTime < minFireInterval) return;
        lastFireTime = Time.time;

        if (!arrowPrefab || !firePoint) return;

        float dir = (transform.localScale.x < 0) ? 1f : -1f;

        if (skillActive && currentSkill == PeasantSkillType.MultiShot)
        {
            int requiredAP = GetSkillAPCost((int)currentSkill);
            if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
            {
                Debug.Log($"AP가 부족하여 '{currentSkill}' 스킬을 사용할 수 없습니다.");
                return;
            }

            if (AimAndPowerUI.Active)
            {
                ApplyManualAimParallel(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dir);
                AimAndPowerUI.Close();
            }
            else
            {
                ShootMulti_Parallel(laneOffsetY);
            }
            characterAP?.ConsumeAP(requiredAP);
            skillActive = false;
            return;
        }

        if (skillActive && currentSkill == PeasantSkillType.SnipeShot)
        {
            int requiredAP = GetSkillAPCost((int)currentSkill);
            if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
            {
                Debug.Log($"AP가 부족하여 '{currentSkill}' 스킬을 사용할 수 없습니다.");
                return;
            }

            if (AimAndPowerUI.Active)
            {
                ApplyManualAimSnipe(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dir);
                AimAndPowerUI.Close();
            }
            else
            {
                ShootSnipe();
            }
            characterAP?.ConsumeAP(requiredAP);
            skillActive = false;
            return;
        }

        // 기본 공격
        if (AimAndPowerUI.Active)
        {
            // 기본 공격도 AP를 소모하도록 ConsumeAP 호출
            if (characterAP == null || !characterAP.ConsumeAP(basicAttackAPCost)) return;

            ApplyManualAimBasic(AimAndPowerUI.AngleDeg, AimAndPowerUI.Power, dir);
            AimAndPowerUI.Close();
        }
        else
        {
            // 기본 공격도 AP를 소모하도록 ConsumeAP 호출
            if (characterAP == null || !characterAP.ConsumeAP(basicAttackAPCost)) return;
            ShootBasic();
        }
    }

    public string[] GetSkillNames() => new[] { "다발 화살", "저격 화살" };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    // ===== 기본/저격/멀티 =====

    private void ShootBasic()
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias);
        SpawnArrow(v, ArrowType.Normal);
    }

    private void ShootSnipe()
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v0 = new Vector2(dir * shootForce * 1.6f, 0f); // 직선 강조
        SpawnArrow(v0, ArrowType.Snipe);
    }

    // 멀티샷 엔트리 → 현재 Parallel만 사용
    private void ShootMulti()
    {
        ShootMulti_Parallel(laneOffsetY);
        // switch (multiMode)
        // {
        //     case MultiMode.Fan:      ShootMulti_Fan(multiSpreadDeg);     break;
        //     case MultiMode.Parallel: ShootMulti_Parallel(laneOffsetY);   break;
        //     case MultiMode.Burst:    StartCoroutine(ShootMulti_Burst()); break;
        // }
    }

    // 2) 평행 3줄
    private void ShootMulti_Parallel(float offsetY)
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias);

        // 중앙
        SpawnArrowFrom(firePoint.position, v, ArrowType.Normal);

        // 위/아래 라인
        Vector3 upPos   = firePoint.position + new Vector3(0f,  offsetY, 0f);
        Vector3 downPos = firePoint.position + new Vector3(0f, -offsetY, 0f);
        SpawnArrowFrom(upPos,   v, ArrowType.Normal);
        SpawnArrowFrom(downPos, v, ArrowType.Normal);
    }

    // ====== ⬇ 수동 각도/파워 적용 헬퍼(★ 추가된 부분) ======

    /// <summary>각도/파워/방향을 수동 적용해 평행 3줄 발사</summary>
    private void ApplyManualAimParallel(float angleDeg, float power, float dirSign)
    {
        Vector2 baseV = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));

        // 중앙
        SpawnArrowFrom(firePoint.position, baseV, ArrowType.Normal);

        // 위/아래 레인
        Vector3 upPos   = firePoint.position + new Vector3(0f,  laneOffsetY, 0f);
        Vector3 downPos = firePoint.position + new Vector3(0f, -laneOffsetY, 0f);
        SpawnArrowFrom(upPos,   baseV, ArrowType.Normal);
        SpawnArrowFrom(downPos, baseV, ArrowType.Normal);
    }

    /// <summary>각도/파워/방향을 수동 적용해 기본 한 발</summary>
    private void ApplyManualAimBasic(float angleDeg, float power, float dirSign)
    {
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
        SpawnArrow(v, ArrowType.Normal);
    }

    /// <summary>각도/파워/방향을 수동 적용해 저격 한 발(직선 강조)</summary>
    private void ApplyManualAimSnipe(float angleDeg, float power, float dirSign)
    {
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.6f * Mathf.Clamp01(power));
        SpawnArrow(v, ArrowType.Snipe);
    }

    /// <summary>각도(도)와 좌/우 방향부호로 단위 방향 벡터</summary>
    private Vector2 DirFromAngle(float angleDeg, float dirSign)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * Mathf.Sign(dirSign), Mathf.Sin(rad));
    }

    // ===== Spawn 유틸 =====

    private void SpawnArrow(Vector2 velocity, ArrowType type)
    {
        var go = Instantiate(arrowPrefab, firePoint.position, Quaternion.identity);
        go.transform.SetParent(null, true);

        var proj = go.GetComponent<ArrowProjectile>();
        if (!proj) { Debug.LogWarning("[Skill] ArrowProjectile missing on prefab!"); return; }

        proj.arrowType = type;
        proj.SetLifeTime(arrowLife);
        proj.Launch(velocity, gameObject);
    }

    private void SpawnArrowFrom(Vector3 position, Vector2 velocity, ArrowType type)
    {
        var go = Instantiate(arrowPrefab, position, Quaternion.identity);
        go.transform.SetParent(null, true);

        var proj = go.GetComponent<ArrowProjectile>();
        if (!proj) { Debug.LogWarning("[Skill] ArrowProjectile missing on prefab!"); return; }

        proj.arrowType = type;
        proj.SetLifeTime(arrowLife);
        proj.Launch(velocity, gameObject);
    }

    public void ToggleBasicAttack()
    {
        // 기본공격 준비 상태로 둠(스킬 비활성)
        skillActive = false;
        Debug.Log("[Skill] Ready BasicAttack");
    }
}
