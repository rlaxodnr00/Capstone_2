using UnityEngine;

/// <summary>
/// Peasant 전용 스킬 구현 (ICharacterSkill)
/// - 다발 화살: 3갈래 퍼짐
/// - 저격 화살: 거의 직선 궤적(중력 영향 작게)
/// 참고: 화살 발사체는 ArrowProjectile/ArrowType 사용
/// </summary>
public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    [Header("발사 공통")]
    public GameObject arrowPrefab;   // ArrowProjectile 프리팹
    public Transform firePoint;      // 발사 지점(캐릭터 자식)
    public float shootForce = 12f;   // 기본 속도 크기
    public float upwardBias = 2f;    // 상향 보정(낙차 보정)
    public float arrowLife = 5f;     // 자동 제거 시간(초)

    [Header("상태")]
    public PeasantSkillType currentSkill = PeasantSkillType.MultiShot;
    public bool skillActive = false; // 스킬 선택/준비 여부

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
    }

    // =========================
    // ICharacterSkill 구현부
    // =========================

    public void ToggleSkill(int skillIndex)
    {
        var next = (PeasantSkillType)skillIndex;

        // 같은 스킬을 다시 누르면 취소
        if (skillActive && currentSkill.Equals(next))
        {
            skillActive = false;
            // 머리 위 인디케이터를 쓰는 경우, 여기서 비워주면 즉시 반영됨
            // (SkillUIManager에서 처리 중이면 생략 가능)
            return;
        }

        currentSkill = next;
        skillActive = true;
    }

    public void OnSkillShoot()
    {
        if (!skillActive) return;

        switch (currentSkill)
        {
            case PeasantSkillType.MultiShot: ShootMulti(); break;
            case PeasantSkillType.SnipeShot: ShootSnipe(); break;
        }

        // 1회 발사 후 해제(원하면 유지하도록 바꿀 수 있음)
        skillActive = false;
    }

    public string[] GetSkillNames()
    {
        // 버튼 라벨용
        return new[] { "다발 화살", "저격 화살" };
    }

    // =========================
    // 실제 스킬 구현
    // =========================

    private void ShootMulti()
    {
        if (!arrowPrefab || !firePoint) return;

        // 좌/우 부호 (프로젝트 좌우 플립 규칙에 맞게 필요 시 반대로)
        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 baseV = new Vector2(dirSign * shootForce, upwardBias);

        float spreadDeg = 15f; // 확산 각도(±15°)
        for (int i = -1; i <= 1; i++)
        {
            Quaternion rot = Quaternion.AngleAxis(i * spreadDeg, Vector3.forward);
            Vector2 v = rot * baseV;
            SpawnArrow(v, ArrowType.Normal);
        }
    }

    private void ShootSnipe()
    {
        if (!arrowPrefab || !firePoint) return;

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v0 = new Vector2(dirSign * shootForce * 1.6f, 0f); // 직선 위주, 속도 상향

        SpawnArrow(v0, ArrowType.Snipe);
    }

    private void SpawnArrow(Vector2 velocity, ArrowType type)
    {
        var go = Instantiate(arrowPrefab, firePoint.position, Quaternion.identity);
        go.transform.SetParent(null, true); // 부모 분리(발사 직후 애니메이션 영향 제거)

        var proj = go.GetComponent<ArrowProjectile>();
        if (!proj) return;

        proj.arrowType = type;
        proj.SetLifeTime(arrowLife);     // 원치 않으면 호출 제거
        proj.Launch(velocity, gameObject);
    }
}
