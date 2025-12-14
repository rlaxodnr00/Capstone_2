using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 기사 스킬 컨트롤러(예시):
/// - ToggleSkill() 등으로 스킬을 대기 상태로 만들고,
/// - OnSkillShoot()에서 1회 발사/사용 후 자동으로 기본 상태 복귀.
/// - 스킬 사용 시 WeaponSwap2D로 무기 비주얼을 잠깐 교체했다가 revertDelay 후 자동 복귀.
/// </summary>
public enum KnightSkillType { RushingSpear, IronWall/*, DestructionHammer*/ }

[RequireComponent(typeof(PhotonView))]
public class KnightSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트
    public WeaponSwap2D weaponSwap;           // 비주얼 스왑 컴포넌트
    public CharacterHealth health;            // (선택) IronWall 등 방어 스킬에 사용

    [Header("프리팹")]
    public string spearPrefabName;            // [수정] Resources 폴더에 있는 창 투사체 프리팹 이름
    //public GameObject hammerPrefab;           // 해머 투사체 프리팹 (HammerProjectile/HammerProjectileOwnerSafe 포함)

    [Header("스킬 설정")]
    public int basicAttackAPCost = 15; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 150, 200 }; // 스킬별 AP 소모량 (돌진창, 철벽 순)
    public float launchForce = 15f;           // 투사체의 기본 속도 (x축)
    public float revertDelay = 0.25f;         // 스킬 무기 비주얼 유지 시간(원복 전 지연)
    public bool invertFacingDirection = false; // true로 설정 시, 캐릭터 방향과 반대로 발사
    public float skillCooldown = 5f;          // 스킬 쿨다운(예시)
    public float minFireInterval = 0.1f;      // 연사 방지 최소 간격

    [Header("근접 공격 설정")]
    public int meleeAttackDamage = 25;        // 근접 공격 데미지
    public float meleeAttackRange = 1.2f;     // 근접 공격 범위
    public Vector2 meleeHitOffset = new Vector2(0.7f, 0f); // 캐릭터 앞쪽 오프셋
    public LayerMask targetLayer;             // 공격 대상 레이어 (예: Enemy)

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource; // 인스펙터에서 할당하거나 Awake에서 GetComponent
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 돌진창, 철벽 방패 순

    private bool _skillActive;                // 스킬 대기 상태 여부 (ICharacterSkill 호환을 위해 public으로 변경 가능)
    private float _lastFireTime;              // 마지막 발사 시각
    private bool _coolingDown;                // 쿨다운 중 여부

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;

    // 발사 타이밍 조절을 위한 임시 저장 변수
    private bool isAttackPending = false;
    private bool isPendingAttackSkill = false;
    private int pendingSkillIndex = -1;
    private float pendingAngle = 0f;
    private float pendingPower = 0f;

    private Animator animator;
    private PhotonView pv;
    private KnightSkillType _currentSkill = KnightSkillType.RushingSpear;
    public KnightSkillType CurrentSkill
    {
        get => _currentSkill;
        set => _currentSkill = value;
    }

    private void Awake()
    {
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
                Debug.Log("[KnightSkillAttack] 턴 종료로 인해 공격 대기 상태를 리셋합니다.");
                isAttackPending = false;
                isPendingAttackSkill = false;
                pendingSkillIndex = -1;
            }
        }
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "돌진창", "철벽 방패"/*, "파괴의 망치"*/ };

    public Sprite GetBasicAttackIcon() => basicAttackIcon;

    public Sprite[] GetSkillIcons() => skillIcons;



    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public int GetBasicAttackAPCost() => basicAttackAPCost;

    public void ExecuteBasicAttack()
    {
        // [수정] 기본 공격 시에도 PerformAttack을 호출하여 공격 흐름을 시작합니다.
        PerformAttack(false, 0);
    }

    public void ExecuteBasicAttack(float angle, float power)
    {
        if (isAttackPending)
        {
            Debug.LogWarning("[KnightSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        // [수정] 공격 정보를 저장만 합니다.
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
        if (isAttackPending)
        {
            Debug.LogWarning("[KnightSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        // [수정] 공격 정보를 저장만 합니다.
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
        
        if (!isAttackPending)
        {
            Debug.LogWarning("[KnightSkillAttack] FireProjectileNow 호출되었지만 isAttackPending이 false입니다.");
            return;
        }

        // AttackFlowManager로부터 받은 값으로 스킬을 실행합니다.
        float dirSign = (transform.localScale.x < 0) ? 1f : -1f;

        if (isPendingAttackSkill) // 스킬 공격
        {
            var skillType = (KnightSkillType)pendingSkillIndex;
            if (skillType == KnightSkillType.RushingSpear) pv.RPC(nameof(UseSpearRPC), RpcTarget.All, dirSign, pendingAngle, pendingPower); // 파워는 데미지
            else if (skillType == KnightSkillType.IronWall) pv.RPC(nameof(UseIronWallRPC), RpcTarget.All, pendingAngle, pendingPower); // 각도는 턴, 파워는 감소율
        }
        else // 기본 공격
        {
            // 근접 공격 판정은 공격을 시작한 클라이언트에서만 실행합니다.
            ApplyMeleeAttack(pendingAngle, pendingPower);
        }

        // [추가] 공격 완료 후 상태 리셋
        isAttackPending = false;
        isPendingAttackSkill = false;
        pendingSkillIndex = -1;
        
        // [추가] 공격 애니메이션을 Idle로 전환
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null)
        {
            StartCoroutine(ResetToIdleAfterAttack());
        }
    }
    
    private System.Collections.IEnumerator ResetToIdleAfterAttack()
    {
        yield return new WaitForSeconds(0.3f);
        var anim = GetComponent<CharacterAnimation>();
        if (anim != null && anim.animator != null)
        {
            if (!anim.animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
            {
                anim.SetIdle();
            }
        }
    }

    #endregion

    private void PerformAttack(bool isSkill, int skillIndex)
    {
        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

        // 연사/쿨다운 체크
        if (_coolingDown || Time.time - _lastFireTime < minFireInterval) return;

        int requiredAP;
        if (isSkill)
        {
            requiredAP = GetSkillAPCost(skillIndex);
        }
        else
        {
            requiredAP = basicAttackAPCost;
        }

        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 공격할 수 없습니다.");
            return;
        }

        _lastFireTime = Time.time;

        // [수정] 이 메서드는 더 이상 AttackFlow를 시작하지 않습니다.
        // SkillUIManager가 AttackFlow를 관리하고, 완료 시 ExecuteSkill(index, angle, power) 또는
        // ExecuteBasicAttack(angle, power)을 직접 호출합니다.
        // 따라서 이 메서드의 내용은 비워두거나, 필요한 경우 최소한의 상태 준비 로직만 남깁니다.
        Debug.LogWarning("PerformAttack is called, but it should be handled by SkillUIManager.");
    }

    [PunRPC]
    private void UseSpearRPC(float dirSign, float angleDeg, float power)
    {
        // (A) 비주얼: 창으로 잠깐 스왑
        weaponSwap?.SwapOnce(SkillVisual.Spear, revertDelay);

        // (B) 투사체 생성/발사
        if (pv.IsMine && !string.IsNullOrEmpty(spearPrefabName) && firePoint)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad) * dirSign, Mathf.Sin(rad));
            Vector2 velocity = dir * launchForce;

            // [수정] PhotonNetwork.Instantiate를 사용하여 네트워크를 통해 투사체를 생성합니다.
            // 프리팹은 반드시 "Resources" 폴더 안에 있어야 합니다.
            var go = PhotonNetwork.Instantiate(spearPrefabName, firePoint.position, firePoint.rotation);
            // [수정] 창 프리팹에 붙어있는 ArrowProjectile 스크립트를 가져옵니다.
            var proj = go.GetComponent<ArrowProjectile>(); 
            if (proj != null)
            {
                proj.SetDamageMultiplier(power); // 창 피해량 스케일
                proj.Launch(velocity, gameObject);
            }
        }
    }

    // 파워 값에 따라 버프 지속시간이나 효과가 달라지도록 수정 가능
    [PunRPC] // [수정] 각도(angle)와 파워(power)를 모두 받도록 변경
    private void UseIronWallRPC(float angle, float power)
    {
        // (A) 비주얼: 방패(쉴드) 스왑
        weaponSwap?.SwapOnce(SkillVisual.Shield, revertDelay);

        // (B) 방어 버프는 소유자 클라이언트가 요청하여 모든 클라이언트에 동기화합니다.
        if (pv.IsMine && health != null)
        { // [수정] 각도는 턴, 파워는 피해 감소율로 변환
            int turns = Mathf.RoundToInt(Mathf.Lerp(1, 3, angle / 90f)); // 각도(0~90)에 따라 1~3턴 지속
            float reduction = Mathf.Lerp(0.25f, 0.75f, power); // 파워(0~1)에 따라 25%~75% 피해 감소
            // [수정] CharacterHealth에 새로 추가할 턴 기반 RPC 함수를 호출합니다.
            health.RequestDamageReductionByTurn(reduction, turns);
        }
    }

    // ICharacterSkill 인터페이스 구현
    public bool IsRangedAttack(bool isSkill, int skillIndex)
    {
        // [수정] 모든 공격을 원거리 UI 흐름으로 처리
        return true;
    }

    //private void UseHammer(float dirSign)
    //{
    //    // (A) 비주얼: 해머 스왑
    //    weaponSwap?.SwapOnce(SkillVisual.Hammer, revertDelay, this);

    //    // (B) 투사체 생성/발사(포물선 느낌)
    //    if (hammerPrefab && firePoint)
    //    {
    //        var go = Instantiate(hammerPrefab, firePoint.position, Quaternion.identity);
    //        var rb = go.GetComponent<Rigidbody2D>();
    //        if (rb)
    //        {
    //            rb.linearVelocity = new Vector2(dirSign * launchForce * 0.7f, 5f);
    //        }

    //        // (선택) 소유자 주입(자기 자신 피해 무시 등)
    //        var safe = go.GetComponent<HammerProjectileOwnerSafe>();
    //        if (safe) safe.Init(gameObject);
    //    }
    //}

    private IEnumerator Co_Cooldown(float seconds)
    {
        _coolingDown = true;
        yield return new WaitForSeconds(seconds);
        _coolingDown = false;
    }

    private IEnumerator WaitForAttackAnimationAndFire()
    {
        if (!pv.IsMine)
        {
            isAttackPending = false;
            yield break;
        }
        
        // [추가] 타임아웃 설정 (최대 3초 대기)
        float timeout = 3f;
        float elapsed = 0f;
        
        // [수정] Casting 상태가 완료되거나 Attack 상태로 전환될 때까지 기다립니다.
        bool hasCheckedCasting = false;
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
            elapsed += Time.deltaTime;
            
            if (!hasCheckedCasting && animator.GetCurrentAnimatorStateInfo(0).IsName("casting"))
            {
                float castingProgress = animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1;
                if (castingProgress >= 0.9f)
                {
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
                Debug.LogWarning("[KnightSkillAttack] Attack 애니메이션 시작 타임아웃. 공격을 강제로 실행합니다.");
                if (isAttackPending)
                {
                    FireProjectileNow();
                }
                yield break;
            }
            yield return null;
        }

        // [수정] 사운드 재생 시점을 'attack' 애니메이션 시작 지점으로 변경합니다.
        if (isPendingAttackSkill)
        {
            if (pendingSkillIndex >= 0 && pendingSkillIndex < skillSounds.Length)
                PlaySound(skillSounds[pendingSkillIndex]);
        }
        else
            PlaySound(basicAttackSound);

        // 'Attack' 상태로 들어왔으므로, 애니메이션이 절반(0.5f) 재생될 때까지 기다립니다.
        elapsed = 0f;
        timeout = 2f;
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") &&
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeout)
            {
                Debug.LogWarning("[KnightSkillAttack] Attack 애니메이션 재생 타임아웃. 공격을 강제로 실행합니다.");
                break;
            }
            yield return null;
        }

        // 발사 조건이 충족되면 발사
        if (isAttackPending)
        {
            FireProjectileNow();
        }
        else
        {
            Debug.LogWarning("[KnightSkillAttack] isAttackPending이 false입니다. 공격을 취소합니다.");
        }
    }

    /// <summary>
    /// 근접 공격 판정 로직을 실행합니다.
    /// </summary>
    private void ApplyMeleeAttack(float angle, float power)
    {
        // 피해량
        float powerMul = Mathf.Max(0.01f, pendingPower == 0f ? 1f : pendingPower);
        int damageToApply = Mathf.RoundToInt(meleeAttackDamage * powerMul);
        // [수정] 공격 시점에 자신의 레이어를 확인하고 상대팀 레이어를 공격 대상으로 설정합니다.
        // Start()에서 설정하면, 캐릭터의 레이어가 스폰 후 TeamManager에 의해 설정될 때,
        // Start()가 먼저 호출되어 잘못된 targetLayer를 설정할 수 있습니다.
        // 따라서 공격하는 시점에 매번 확인하는 것이 가장 안전합니다.
        int myLayer = gameObject.layer;
        string myLayerName = LayerMask.LayerToName(myLayer);

        if (myLayerName == "BlueTeam")
        {
            targetLayer = LayerMask.GetMask("RedTeam");
        }
        else if (myLayerName == "RedTeam")
        {
            targetLayer = LayerMask.GetMask("BlueTeam");
        }

        // [수정] 각도와 파워에 따라 사거리와 데미지를 조절합니다.
        float currentMeleeAttackRange = Mathf.Lerp(1.0f, 2.5f, angle / 90f); // 각도(0~90)에 따라 사거리 1.0 ~ 2.5로 조절
        int currentMeleeAttackDamage = Mathf.RoundToInt(Mathf.Lerp(15, 40, power)); // 파워(0~1)에 따라 데미지 15 ~ 40으로 조절

        // 캐릭터의 현재 방향에 따라 공격 판정 위치를 조정합니다.
        Vector3 center = transform.position + new Vector3(
            (transform.localScale.x < 0 ? -meleeHitOffset.x : meleeHitOffset.x), meleeHitOffset.y, 0f);

        // 지정된 범위 내의 모든 Collider2D를 감지합니다.
        // [수정] 계산된 사거리를 사용합니다.
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, currentMeleeAttackRange, targetLayer);

        foreach (var c in hits)
        {
            // [수정] CharacterCombat 컴포넌트를 찾아 데미지 적용을 '요청'합니다.
            var enemyCombat = c.GetComponent<CharacterCombat>();
            if (enemyCombat != null)
            {
                // RequestTakeDamage는 내부적으로 RPC를 호출하여 모든 클라이언트의 체력을 동기화합니다.
                // meleeAttackDamage => damageToApply 로 교체
                enemyCombat.RequestTakeDamage(damageToApply, pv);
            }
        }
        Debug.Log($"기사 기본 공격: {hits.Length}명의 적에게 {damageToApply} 데미지 적용.");
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 center = transform.position + new Vector3(
            (transform.localScale.x < 0 ? -meleeHitOffset.x : meleeHitOffset.x), meleeHitOffset.y, 0f);
        Gizmos.DrawWireSphere(center, meleeAttackRange);
    }
}
