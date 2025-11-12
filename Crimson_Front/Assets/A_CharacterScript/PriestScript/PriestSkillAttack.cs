using UnityEngine;
using System.Collections;

public class PriestSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PriestSkillType { Fireball = 0, ChainLightning = 1 }
    private enum AttackType { Basic, Fireball, ChainLightning }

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

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;
    private AttackType attackToPerform;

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

        // 공격 흐름이 진행 중이면 새 공격을 시작하지 않음
        if (isWaitingForFlow)
        {
            Debug.Log("이미 다른 공격이 진행 중입니다.");
            return;
        }

        if (!firePoint)
        {
            Debug.LogWarning("[Priest] firePoint is null!");
            return;
        }

        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        // AP 확인
        int requiredAP = isSkill ? GetSkillAPCost(skillIndex) : basicAttackAPCost;
        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 공격할 수 없습니다.");
            return;
        }

        // 공격 종류 결정
        bool isRanged = true; // 사제는 모든 공격이 원거리
        if (isSkill)
        {
            // skillIndex를 PriestSkillType으로 변환
            currentSkill = (PriestSkillType)skillIndex;
            attackToPerform = (currentSkill == PriestSkillType.Fireball) ? AttackType.Fireball : AttackType.ChainLightning;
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
                    ApplyManualAimBasic(angle, power, dirSign);
                    break;
                case AttackType.Fireball:
                    ApplyManualAimFireball(angle, power, dirSign);
                    break;
                case AttackType.ChainLightning:
                    ApplyManualAimChain(angle, power, dirSign);
                    break;
            }
            isWaitingForFlow = false;
        });
    }

    public string[] GetSkillNames() => new[] { "파이어볼", "체인 라이트닝" };

    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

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
}
