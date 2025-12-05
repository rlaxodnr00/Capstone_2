using UnityEngine;
using System.Collections;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class PriestSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PriestSkillType { Fireball = 0, ChainLightning = 1 }
    private enum AttackType { Basic, Fireball, ChainLightning }

    [Header("공통")]
    public Transform firePoint;
    public CharacterAP characterAP; // AP 관리 컴포넌트

    [Header("프로젝트/프리팹")]
    public string holyBoltPrefabName; // 스킬 미선택시 기본탄(옵션)
    public string fireballPrefabName; // 파이어볼(폭발은 프리팹에서 처리)
    public string chainPrefabName;    // 체인 라이트닝(체인은 프리팹에서 처리)

    [Header("발사 수치")]
    public int basicAttackAPCost = 30; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 200, 350 }; // 스킬별 AP 소모량 (파이어볼, 체인 라이트닝 순)
    public int[] skillDamages = new int[] { 50, 40 }; // 스킬별 데미지 (파이어볼, 체인 라이트닝 순)
    public float shootForce = 12f;
    public float upwardBias = 0f;
    public float projectileLife = 5f;

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource; // 인스펙터에서 할당하거나 Awake에서 GetComponent
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 파이어볼, 체인 라이트닝 순

    [Header("상태")]
    public PriestSkillType currentSkill = PriestSkillType.Fireball;
    public bool skillActive = false;

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;
    private AttackType attackToPerform;

    // 발사 타이밍 조절을 위한 임시 저장 변수
    private bool isAttackPending = false;
    private bool isPendingAttackSkill = false;
    private int pendingSkillIndex = -1;
    private float pendingAngle = 0f;
    private float pendingPower = 0f;

    private Animator animator;
    private PhotonView pv;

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
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
        animator = GetComponent<Animator>();
        pv = GetComponent<PhotonView>();
    }

    public void ExecuteBasicAttack()
    {
        // [수정] 기본 공격 시에도 PerformAttack을 호출하여 공격 흐름을 시작합니다.
        PerformAttack(false, 0);
    }

    public void ExecuteBasicAttack(float angle, float power)
    {
        // [수정] 공격 정보를 저장만 합니다.
        isAttackPending = true;
        isPendingAttackSkill = false;
        pendingAngle = angle;
        pendingPower = power;
        StartCoroutine(WaitForAttackAnimationAndFire());
    }

    public void ExecuteSkill(int skillIndex)
    {
        PerformAttack(true, skillIndex);
    }
    
    public void ExecuteSkill(int skillIndex, float angle, float power)
    {
        // [수정] 공격 정보를 저장만 합니다.
        isAttackPending = true;
        isPendingAttackSkill = true;
        pendingSkillIndex = skillIndex;
        pendingAngle = angle;
        pendingPower = power;
        StartCoroutine(WaitForAttackAnimationAndFire());
    }

    public void FireProjectileNow()
    {
        pv.RPC(nameof(FireProjectileNowRPC), RpcTarget.All);
        if (!isAttackPending) return;

        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        if (isPendingAttackSkill) // 스킬 공격
        {
            var skillType = (PriestSkillType)pendingSkillIndex;
            if (skillType == PriestSkillType.Fireball)
                ApplyManualAimFireball(pendingAngle, pendingPower, dirSign);
            else if (skillType == PriestSkillType.ChainLightning)
                ApplyManualAimChain(pendingAngle, pendingPower, dirSign);
        }
        else // 기본 공격
        {
            ApplyManualAimBasic(pendingAngle, pendingPower, dirSign);
        }

        isAttackPending = false; // 발사 완료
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
            // [수정] AP 소모는 SkillUIManager에서 처리하므로 여기서는 제거합니다.
            if (isSkill) ExecuteSkill(skillIndex, angle, power); // 공격 정보 저장
            else ExecuteBasicAttack(angle, power); // 공격 정보 저장

            isWaitingForFlow = false;
        });
    }

    public string[] GetSkillNames() => new[] { "파이어볼", "체인 라이트닝" };

    public Sprite GetBasicAttackIcon() => basicAttackIcon;

    public Sprite[] GetSkillIcons() => skillIcons;



    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public int GetBasicAttackAPCost() => basicAttackAPCost;

    public bool IsRangedAttack(bool isSkill, int skillIndex)
    {
        // 사제는 기본 공격과 모든 스킬이 원거리입니다.
        return true;
    }

    private void ApplyManualAimBasic(float angleDeg, float power, float dirSign)
    {
        if (string.IsNullOrEmpty(holyBoltPrefabName)) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
        SpawnProjectile(holyBoltPrefabName, firePoint.position, v, 15); // 기본 공격 데미지 15
    }

    private void ApplyManualAimFireball(float angleDeg, float power, float dirSign)
    {
        if (string.IsNullOrEmpty(fireballPrefabName)) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.0f * Mathf.Clamp01(power));
        SpawnProjectile(fireballPrefabName, firePoint.position, v, skillDamages[0]); // 파이어볼 데미지
    }

    private void ApplyManualAimChain(float angleDeg, float power, float dirSign)
    {

        if (string.IsNullOrEmpty(chainPrefabName)) return;

        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.2f * Mathf.Clamp01(power));
        SpawnProjectile(chainPrefabName, firePoint.position, v, skillDamages[1]); // 체인 라이트닝 데미지
    }
    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    private Vector2 DirFromAngle(float angleDeg, float dirSign)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * Mathf.Sign(dirSign), Mathf.Sin(rad));
    }

    // ===== 공통 스폰 유틸 =====

    private void SpawnProjectile(string prefabName, Vector3 position, Vector2 velocity, int damage)
    {
        if (!pv.IsMine) return;
        var go = PhotonNetwork.Instantiate(prefabName, position, Quaternion.identity);
        go.transform.SetParent(null, true);
        
        // [수정] 체인 라이트닝과 다른 투사체의 로직을 분리합니다.
        if (prefabName == chainPrefabName)
        {
            // 체인 라이트닝의 경우, ArrowProjectile을 사용합니다.
            var arrowProjectile = go.GetComponent<ArrowProjectile>();
            if (arrowProjectile != null)
            {
                arrowProjectile.damage = damage;
                arrowProjectile.SetDamageMultiplier(pendingPower);
                // ★★★ 중요: owner 정보(this.gameObject)를 전달하여 데미지가 들어가도록 합니다.
                arrowProjectile.Launch(velocity, this.gameObject);
            }
        }
        else
        {
            // 기본 공격과 파이어볼은 기존의 HolyProjectile을 사용합니다.
            var holyProjectile = go.GetComponent<HolyProjectile>();
            if (holyProjectile != null)
            {
                holyProjectile.damage = damage;
                holyProjectile.SetDamageMultiplier(pendingPower);
                holyProjectile.Launch(velocity, this.projectileLife, this.gameObject);
            }
        }
    }

    [PunRPC]
    private void FireProjectileNowRPC()
    {

    }

    private IEnumerator WaitForAttackAnimationAndFire()
    {
        // [수정] 사운드 재생 시점을 코루틴 시작으로 앞당깁니다.
        // 'Attack' 상태로 전환될 때까지 기다립니다.
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
            yield return null;
        }

        // [수정] 사운드 재생 시점을 'attack' 애니메이션 시작 지점으로 변경합니다.
        if (isPendingAttackSkill) {
            if (pendingSkillIndex >= 0 && pendingSkillIndex < skillSounds.Length) {
                pv.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
            }
        } else {
        }

        // 'Attack' 상태로 전환될 때까지 기다립니다.
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
            yield return null;
        }

        // 'Attack' 상태로 들어왔으므로, 애니메이션이 절반(0.5f) 재생될 때까지 기다립니다.
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") &&
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            yield return null;
        }

        // 발사 조건이 충족되면 발사 (다른 애니메이션으로 바뀌지 않았는지 확인)
        if (animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
            FireProjectileNow();
    }
    [PunRPC]
    private void PlaySkillSoundRPC(int skillIndex) {
        if (skillIndex >= 0 && skillIndex < skillSounds.Length) {
            PlaySound(skillSounds[skillIndex]);
        }
    }
}
