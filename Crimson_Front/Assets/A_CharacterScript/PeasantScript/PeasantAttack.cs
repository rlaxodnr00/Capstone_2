using UnityEngine;

// 미사용 수정 안함

public class PeasantAttack : MonoBehaviour
{
    public GameObject arrowPrefab;
    public Transform firePoint;

    [Header("Ballistics")]
    public float shootForce = 12f;     // 기본 발사 속도 크기
    public float upwardBias = 2f;      // 초기 상향 보정(낙차 보정)
    public float arrowLife = 5f;

    private void Awake()
    {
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
}
