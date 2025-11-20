using UnityEngine;

// 미사용 수정 안함

public class PriestAttack : MonoBehaviour
{
    [Header("Basic (Holy Bolt)")]
    public GameObject boltPrefab;     // 기본 탄(홀리 볼트 등)
    public Transform firePoint;

    [Header("Ballistics")]
    public float shootForce = 12f;    // 발사 속도 크기
    public float upwardBias = 0f;     // 상향 보정(필요시)
    public float projectileLife = 5f; // 생존 시간

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
    }

    // 기본 단발: 애니 이벤트나 입력에서 호출
    public void OnShoot()
    {
        if (!boltPrefab || !firePoint) return;

        // Peasant와 동일한 방향 부호 규칙 유지
        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        // 직선 위주 기본 발사(필요시 upwardBias로 낙차 보정)
        Vector2 v0 = new Vector2(dirSign * shootForce, upwardBias);

        SpawnProjectile(firePoint.position, v0);
    }

    private void SpawnProjectile(Vector3 position, Vector2 velocity)
    {
        var go = Instantiate(boltPrefab, position, Quaternion.identity);
        go.transform.SetParent(null, true);

        // 1) Rigidbody2D가 있으면 직접 속도 부여
        var rb = go.GetComponent<Rigidbody2D>();
        if (rb) rb.linearVelocity = velocity;

        // 2) (선택) ArrowProjectile처럼 Launch/SetLifeTime 패턴이 있으면 활용
        //    프리팹에 그런 컴포넌트가 없다면 아래 Destroy 타이머만으로도 OK
        var launch = go.GetComponent(typeof(Component)) as object;
        // 여기선 구체 타입 의존 없이 생존 시간만 관리
        if (projectileLife > 0f) Destroy(go, projectileLife);
    }
}
