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
    public int[] skillAPCosts = new int[] { 200, 320 }; // 스킬별 AP 소모량 (파이어볼, 체인 라이트닝 순)
    public int[] skillDamages = new int[] { 60, 40 }; // 스킬별 데미지 (파이어볼, 체인 라이트닝 순)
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

    private void OnEnable()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded += HandleTurnEnded;
        }
    }

    private void OnDisable()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnEnded -= HandleTurnEnded;
        }
    }

    private void HandleTurnEnded(GameObject endedCharacter)
    {
        if (endedCharacter == gameObject && pv != null && pv.IsMine)
        {
            // [추가] 턴 종료 시 공격 대기 상태를 리셋
            if (isAttackPending)
            {
                Debug.Log("[PriestSkillAttack] 턴 종료로 인해 공격 대기 상태를 리셋합니다.");
                isAttackPending = false;
                isPendingAttackSkill = false;
                pendingSkillIndex = -1;
            }
        }
    }

    public void ExecuteBasicAttack()
    {
        // [수정] 기본 공격 시에도 PerformAttack을 호출하여 공격 흐름을 시작합니다.
        PerformAttack(false, 0);
    }

    public void ExecuteBasicAttack(float angle, float power)
    {
        // [수정] 공격 정보를 저장만 합니다.
        if (isAttackPending)
        {
            Debug.LogWarning("[PriestSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        isAttackPending = true;
        isPendingAttackSkill = false;
        pendingAngle = angle;
        pendingPower = power;
        
        // [추가] Attack 트리거를 명시적으로 발동하여 애니메이션을 Attack 상태로 전환
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null && anim.animator != null)
        {
            anim.animator.ResetTrigger("Attack");
            anim.SetAttack();
        }
        
        StartCoroutine(WaitForAttackAnimationAndFire());
    }

    public void ExecuteSkill(int skillIndex)
    {
        PerformAttack(true, skillIndex);
    }
    
    public void ExecuteSkill(int skillIndex, float angle, float power)
    {
        // [수정] 공격 정보를 저장만 합니다.
        if (isAttackPending)
        {
            Debug.LogWarning("[PriestSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        isAttackPending = true;
        isPendingAttackSkill = true;
        pendingSkillIndex = skillIndex;
        pendingAngle = angle;
        pendingPower = power;
        
        // [추가] Attack 트리거를 명시적으로 발동하여 애니메이션을 Attack 상태로 전환
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null && anim.animator != null)
        {
            anim.animator.ResetTrigger("Attack");
            anim.SetAttack();
        }
        
        StartCoroutine(WaitForAttackAnimationAndFire());
    }

    public void FireProjectileNow()
    {
        if (!pv.IsMine) return; // 소유자만 실행
        
        pv.RPC(nameof(FireProjectileNowRPC), RpcTarget.All);
        if (!isAttackPending)
        {
            Debug.LogWarning("[PriestSkillAttack] FireProjectileNow 호출되었지만 isAttackPending이 false입니다.");
            return;
        }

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

        // [추가] 공격 완료 후 상태 리셋
        isAttackPending = false;
        isPendingAttackSkill = false;
        pendingSkillIndex = -1;
        
        // [추가] 공격 애니메이션을 Idle로 전환
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null)
        {
            // 약간의 지연 후 Idle로 전환 (공격 애니메이션이 끝날 시간을 줌)
            StartCoroutine(ResetToIdleAfterAttack());
        }
    }
    
    private IEnumerator ResetToIdleAfterAttack()
    {
        yield return new WaitForSeconds(0.3f); // 공격 애니메이션 종료 대기
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null && anim.animator != null)
        {
            // Attack 애니메이션이 더 이상 재생 중이 아니면 Idle로 전환
            if (!anim.animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
            {
                anim.SetIdle();
            }
        }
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

        // [수정] 이 메서드는 더 이상 AttackFlow를 시작하지 않습니다.
        // SkillUIManager가 AttackFlow를 관리하므로, 이 메서드의 내용은 비워둡니다.
        Debug.LogWarning("PerformAttack is called, but it should be handled by SkillUIManager.");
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
        Vector2 v = DirFromAngle(angleDeg, dirSign) * shootForce;
        SpawnProjectile(holyBoltPrefabName, firePoint.position, v, 15); // 기본 공격 데미지 15
    }

    private void ApplyManualAimFireball(float angleDeg, float power, float dirSign)
    {
        if (string.IsNullOrEmpty(fireballPrefabName)) return;
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.0f);
        SpawnProjectile(fireballPrefabName, firePoint.position, v, skillDamages[0]); // 파이어볼 데미지
    }

    private void ApplyManualAimChain(float angleDeg, float power, float dirSign)
    {

        if (string.IsNullOrEmpty(chainPrefabName)) return;

        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.2f);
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
        
        // [수정] InstantiationData로 속도, 데미지, 파워, 생존시간, owner의 PhotonView ID를 전달합니다.
        int ownerViewID = pv.ViewID;
        object[] instantiationData = new object[]
        {
            velocity.x, velocity.y, // 속도 벡터 (Vector2는 직접 전달할 수 없으므로 x, y로 분리)
            damage,
            pendingPower,
            prefabName == chainPrefabName ? 0 : 1, // 0: ArrowProjectile, 1: HolyProjectile
            projectileLife, // 생존 시간
            ownerViewID // owner의 PhotonView ID
        };
        
        var go = PhotonNetwork.Instantiate(prefabName, position, Quaternion.identity, 0, instantiationData);
        go.transform.SetParent(null, true);
        
        // [추가] 로컬 클라이언트에서는 즉시 Launch를 호출하여 owner를 설정합니다.
        // OnPhotonInstantiate에서도 설정되지만, 로컬에서 명시적으로 설정하는 것이 안전합니다.
        if (prefabName == chainPrefabName)
        {
            var arrowProjectile = go.GetComponent<ArrowProjectile>();
            if (arrowProjectile != null)
            {
                arrowProjectile.damage = damage;
                arrowProjectile.SetDamageMultiplier(pendingPower);
                arrowProjectile.Launch(velocity, this.gameObject);
            }
        }
        else
        {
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
        // RPC는 주로 사운드나 이펙트 동기화용입니다.
        // 투사체 생성은 소유자 클라이언트에서만 수행되므로 여기서는 추가 작업이 필요 없습니다.
    }

    private IEnumerator WaitForAttackAnimationAndFire()
    {
        if (!pv.IsMine)
        {
            // 소유자가 아니면 코루틴을 종료합니다.
            isAttackPending = false;
            yield break;
        }
        
        // [추가] 타임아웃 설정 (최대 3초 대기)
        float timeout = 3f;
        float elapsed = 0f;
        
        // [수정] Casting 상태가 완료되거나 Attack 상태로 전환될 때까지 기다립니다.
        // Casting 상태를 먼저 확인하고, Casting이 완료되면 Attack 트리거를 강제로 발동합니다.
        bool hasCheckedCasting = false;
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
            elapsed += Time.deltaTime;
            
            // Casting 상태를 확인하고, Casting이 완료되면 Attack 트리거를 강제로 발동
            if (!hasCheckedCasting && animator.GetCurrentAnimatorStateInfo(0).IsName("casting"))
            {
                // Casting 애니메이션이 진행 중이면 완료를 기다립니다.
                float castingProgress = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1;
                if (castingProgress >= 0.9f) // Casting이 거의 완료되면
                {
                    // Attack 트리거를 강제로 발동
                    var anim = GetComponent<CharacterAnimation>();
                    if (anim != null && anim.animator != null)
                    {
                        anim.animator.ResetTrigger("Attack");
                        anim.SetAttack();
                    }
                    hasCheckedCasting = true;
                }
            }
            else if (!hasCheckedCasting && elapsed > 0.5f)
            {
                // Casting 상태가 아니거나 0.5초가 지나도 Attack 상태가 아니면 Attack 트리거를 강제로 발동
                var anim = GetComponent<CharacterAnimation>();
                if (anim != null && anim.animator != null)
                {
                    anim.animator.ResetTrigger("Attack");
                    anim.SetAttack();
                }
                hasCheckedCasting = true;
            }
            
            if (elapsed >= timeout)
            {
                Debug.LogWarning("[PriestSkillAttack] Attack 애니메이션 시작 타임아웃. 공격을 강제로 실행합니다.");
                // 타임아웃 시 공격을 강제로 실행
                if (isAttackPending)
                {
                    FireProjectileNow();
                }
                yield break;
            }
            yield return null;
        }

        // [수정] 사운드 재생 시점을 'attack' 애니메이션 시작 지점으로 변경합니다.
        if (isPendingAttackSkill) {
            if (pendingSkillIndex >= 0 && pendingSkillIndex < skillSounds.Length) {
                pv.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
            }
        }

        // 'Attack' 상태로 들어왔으므로, 애니메이션이 절반(0.5f) 재생될 때까지 기다립니다.
        elapsed = 0f;
        timeout = 2f; // 애니메이션 재생 타임아웃
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") &&
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeout)
            {
                Debug.LogWarning("[PriestSkillAttack] Attack 애니메이션 재생 타임아웃. 공격을 강제로 실행합니다.");
                break;
            }
            yield return null;
        }

        // 발사 조건이 충족되면 발사 (다른 애니메이션으로 바뀌지 않았는지 확인)
        if (isAttackPending)
        {
            FireProjectileNow();
        }
        else
        {
            Debug.LogWarning("[PriestSkillAttack] isAttackPending이 false입니다. 공격을 취소합니다.");
        }
    }
    [PunRPC]
    private void PlaySkillSoundRPC(int skillIndex) {
        if (skillIndex >= 0 && skillIndex < skillSounds.Length) {
            PlaySound(skillSounds[skillIndex]);
        }
    }
}
