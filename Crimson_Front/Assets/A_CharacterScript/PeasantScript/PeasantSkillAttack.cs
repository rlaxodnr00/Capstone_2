using UnityEngine;
using System.Collections;

public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    // 멀티샷 패턴 (현재는 Parallel만 사용 중)
    public enum MultiMode { Parallel, Fan, Burst }
    private enum AttackType { Basic, MultiShot, SnipeShot }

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

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;
    private AttackType attackToPerform;

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
    }

    public void ExecuteBasicAttack()
    {
        PerformAttack(false, 0);
    }

    public void ExecuteSkill(int skillIndex)
    {
        PerformAttack(true, skillIndex);
    }

    private void PerformAttack(bool isSkill, int skillIndex)
    {
        if (Time.time - lastFireTime < minFireInterval) return;
        lastFireTime = Time.time;

        if (!arrowPrefab || !firePoint) return;

        // 공격 흐름이 진행 중이면 새 공격을 시작하지 않음
        if (isWaitingForFlow)
        {
            Debug.Log("이미 다른 공격이 진행 중입니다.");
            return;
        }

        float dir = (transform.localScale.x < 0) ? 1f : -1f;

        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

        // AP 확인
        int requiredAP = isSkill ? GetSkillAPCost(skillIndex) : basicAttackAPCost;
        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 공격할 수 없습니다.");
            return;
        }

        // 공격 종류 결정
        bool isRanged = true; // 농부는 모든 공격이 원거리
        if (isSkill)
        {
            // skillIndex를 PeasantSkillType으로 변환
            currentSkill = (PeasantSkillType)skillIndex;
            attackToPerform = (currentSkill == PeasantSkillType.MultiShot) ? AttackType.MultiShot : AttackType.SnipeShot;
        }
        else
        {
            attackToPerform = AttackType.Basic;
        }

        isWaitingForFlow = true;
        AttackFlowManager.Instance.StartFlow(this, transform, isRanged, (angle, power) =>
        {
            // AP 소모
            if (characterAP == null || !characterAP.ConsumeAP(requiredAP)) return;

            // 공격 실행
            switch (attackToPerform)
            {
                case AttackType.Basic:
                    ApplyManualAimBasic(angle, power, dir);
                    break;
                case AttackType.MultiShot:
                    ApplyManualAimParallel(angle, power, dir);
                    break;
                case AttackType.SnipeShot:
                    ApplyManualAimSnipe(angle, power, dir);
                    break;
            }
            isWaitingForFlow = false;
        });
    }

    public string[] GetSkillNames() => new[] { "다발 화살", "저격 화살" };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    /// <summary>각도/파워/방향을 수동 적용해 기본 한 발</summary>
    private void ApplyManualAimBasic(float angleDeg, float power, float dirSign)
    {
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
        SpawnArrow(v, ArrowType.Normal);
    }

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
}
