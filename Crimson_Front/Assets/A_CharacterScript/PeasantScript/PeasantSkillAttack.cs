using UnityEngine;
using System.Collections;

public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    //  멀티샷 패턴 모드
    public enum MultiMode { Parallel, Fan, Burst }

    [Header("공통")]
    public GameObject arrowPrefab;
    public Transform firePoint;

    [Header("수치")]
    public float shootForce = 12f;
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

        if (!arrowPrefab || !firePoint)
        {
            Debug.LogWarning("[Skill] arrowPrefab or firePoint is null!");
            return;
        }

        if (skillActive)
        {
            Debug.Log($"[Skill] SHOOT {currentSkill}");
            switch (currentSkill)
            {
                case PeasantSkillType.MultiShot:
                    ShootMulti(); // ⬅ 모드에 따라 3갈래
                    break;
                case PeasantSkillType.SnipeShot:
                    ShootSnipe();
                    break;
            }
            skillActive = false; // 1회 소모 (원하면 유지 가능)
        }
        else
        {
            Debug.Log("[Skill] SHOOT Basic");
            ShootBasic();
        }
    }

    public string[] GetSkillNames() => new[] { "다발 화살", "저격 화살" };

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

    // 멀티샷 엔트리 → 모드 분기
    private void ShootMulti()
    {
        ShootMulti_Parallel(laneOffsetY);
        // switch (multiMode)
        // {
        //     case MultiMode.Fan: ShootMulti_Fan(multiSpreadDeg); break;
        //     case MultiMode.Parallel: ShootMulti_Parallel(laneOffsetY); break;
        //     case MultiMode.Burst: StartCoroutine(ShootMulti_Burst()); break;
        // }
    }

    // 1) 부채꼴: 좌/중/우 각도 회전 (작동 안됌 )
    // private void ShootMulti_Fan(float spreadDeg)
    // {
    //     float dir = (transform.localScale.x < 0) ? 1f : -1f;
    //     Vector2 baseV = new Vector2(dir * shootForce, upwardBias);

    //     for (int i = -1; i <= 1; i++)
    //     {
    //         var v = (Vector2)(Quaternion.AngleAxis(i * spreadDeg, Vector3.forward) * baseV);
    //         SpawnArrow(v, ArrowType.Normal);
    //     }
    // }
    
    // 2) 평행 3줄: 같은 방향/속도, 시작 위치만 위/아래로(작동 안됌)
    private void ShootMulti_Parallel(float offsetY)
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias);

        // 중앙
        SpawnArrowFrom(firePoint.position, v, ArrowType.Normal);

        // 위/아래 라인
        Vector3 upPos = firePoint.position + new Vector3(0f, offsetY, 0f);
        Vector3 downPos = firePoint.position + new Vector3(0f, -offsetY, 0f);
        SpawnArrowFrom(upPos, v, ArrowType.Normal);
        SpawnArrowFrom(downPos, v, ArrowType.Normal);
    }

    // 3) 연속 3발: 중앙→좌→우(혹은 좌→중→우) 순서로 짧은 딜레이
    // private IEnumerator ShootMulti_Burst()
    // {
    //     float dir = (transform.localScale.x < 0) ? 1f : -1f;
    //     Vector2 baseV = new Vector2(dir * shootForce, upwardBias);

    //     // 1발
    //     SpawnArrow(baseV, ArrowType.Normal);
    //     yield return new WaitForSeconds(burstDelay);

    //     // 2발
    //     var vL = (Vector2)(Quaternion.AngleAxis(-multiSpreadDeg, Vector3.forward) * baseV);
    //     SpawnArrow(vL, ArrowType.Normal);
    //     yield return new WaitForSeconds(burstDelay);

    //     // 3발
    //     var vR = (Vector2)(Quaternion.AngleAxis(+multiSpreadDeg, Vector3.forward) * baseV);
    //     SpawnArrow(vR, ArrowType.Normal);
    // }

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
