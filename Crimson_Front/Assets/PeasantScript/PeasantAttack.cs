using UnityEngine;

<<<<<<< HEAD
public class PeasantAttack : MonoBehaviour
{
    public GameObject arrowPrefab;
    public Transform firePoint;

    [Header("Ballistics")]
    public float shootForce = 12f;     // 기본 발사 속도 크기
    public float upwardBias = 2f;      // 초기 상향 보정(낙차 보정)
=======
/// <summary>
/// Peasant 전용 공격: FirePoint에서 화살을 발사하는 로직.
/// - StateMachineBehaviour(AttackShootBehaviour)에서 OnShoot()을 호출합니다.
/// - FirePoint는 "캐릭터의 자식"으로 프리팹/씬에 고정 배치하세요(플레이 중 Instantiate 금지).
/// </summary>
[RequireComponent(typeof(Animator))]
public class PeasantAttack : MonoBehaviour
{
    [Header("Arrow Prefab & Fire Point")]
    [Tooltip("ArrowProjectile이 붙은 프리팹(반드시 Assets의 Prefab 자산)")]
    public GameObject arrowPrefab;

    [Tooltip("발사 지점(캐릭터 자식). 비워두면 이름이 'FirePoint'인 자식을 자동 탐색")]
    public Transform firePoint;

    [Header("Ballistics")]
    [Tooltip("수평 발사 속도(좌/우)")]
    public float shootForce = 12f;

    [Tooltip("초기 위쪽 성분(낙차를 고려한 각도 보정)")]
    public float upwardBias = 2f;

    [Tooltip("화살 생존 시간(초). 0 이하라면 자동 소멸 없음")]
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
    public float arrowLife = 5f;

    private void Awake()
    {
<<<<<<< HEAD
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
    }

    // 단발(기본 화살) 예시
    public void OnShoot()
    {
        if (!arrowPrefab || !firePoint) return;

        // 방향 부호: 필요시 반대로 바꿔 테스트
        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        // 기본 진행 벡터: 수평 + 상향 보정
        Vector2 baseV = new Vector2(dirSign * shootForce, upwardBias);

        SpawnArrow(baseV);  // 기본 화살
    }

    // 멀티샷: 벡터 자체를 회전해서 퍼뜨린다 (속도 크기/상향 유지)
    public void ShootMulti(float spreadDeg = 15f)
    {
        if (!arrowPrefab || !firePoint) return;

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 baseV = new Vector2(dirSign * shootForce, upwardBias);

        for (int i = -1; i <= 1; i++)
        {
            Quaternion rot = Quaternion.AngleAxis(i * spreadDeg, Vector3.forward);
            Vector2 v = rot * baseV;     // ← 크기/상향 보정 유지한 채 각도만 회전
            SpawnArrow(v);
        }
    }

    // 저격샷: 거의 직선으로
    public void ShootSnipe()
    {
        if (!arrowPrefab || !firePoint) return;

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v0 = new Vector2(dirSign * shootForce * 1.6f, 0f); // 직선 위주

        SpawnArrow(v0, isSnipe:true);
    }

    private void SpawnArrow(Vector2 velocity, bool isSnipe = false)
    {
        var go = Instantiate(arrowPrefab, firePoint.position, Quaternion.identity);

        // 부모 분리 (발사 순간 캐릭터 애니에 끌려가지 않도록)
        go.transform.SetParent(null, true);

        var proj = go.GetComponent<ArrowProjectile>();
        if (proj)
        {
            proj.arrowType = isSnipe ? ArrowType.Snipe : ArrowType.Normal;
            proj.SetLifeTime(arrowLife);
            proj.Launch(velocity, gameObject);
        }
    }
=======
        // FirePoint가 지정되지 않았다면 이름으로 자동 탐색
        if (firePoint == null)
        {
            var t = transform.Find("FirePoint");
            if (t != null) firePoint = t;
        }
    }

    /// <summary>
    /// 실제 발사를 수행(AttackShootBehaviour에서 호출).
    /// </summary>
    public void OnShoot()
    {
        if (arrowPrefab == null || firePoint == null)
        {
            Debug.LogWarning("[PeasantAttack] arrowPrefab 또는 firePoint가 비어있습니다.");
            return;
        }

        // 프로젝트마다 좌/우 뒤집기 규칙이 다를 수 있습니다.
        // 아래는 "오른쪽 볼 때 localScale.x < 0"인 세팅에 맞춘 예시입니다.
        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        // 초기 속도(수평 + 위쪽 보정)
        Vector2 v0 = new Vector2(dirSign * shootForce, 0f) + Vector2.up * upwardBias;

        // 화살 생성
        var arrow = Instantiate(arrowPrefab, firePoint.position, Quaternion.identity);

        // 진행 방향으로 회전(시각적 정렬)
        if (v0.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(v0.y, v0.x) * Mathf.Rad2Deg;
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        // 발사체 초기화
        var proj = arrow.GetComponent<ArrowProjectile>();
        if (proj != null)
        {
            proj.SetLifeTime(arrowLife);     // 0 이하라면 자동 소멸 X
            proj.Launch(v0, gameObject);     // owner: 자신(아군/자기피해 방지용)
        }
        else
        {
            Debug.LogWarning("[PeasantAttack] ArrowPrefab에 ArrowProjectile이 없습니다.");
        }
    }

#if UNITY_EDITOR
    // 에디터에서 FirePoint 위치 확인용 기즈모
    private void OnDrawGizmosSelected()
    {
        if (firePoint == null)
        {
            var t = transform.Find("FirePoint");
            if (t != null) firePoint = t;
        }
        if (firePoint != null)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(firePoint.position, 0.06f);
            // 현재 바라보는 방향 표시(짧은 선)
            Vector3 dir = (transform.localScale.x < 0) ? Vector3.right : Vector3.left;
            Gizmos.DrawLine(firePoint.position, firePoint.position + dir * 0.3f);
        }
    }
#endif
>>>>>>> 944ee6be4a10943991581ce52301ba1008b9d72d
}
