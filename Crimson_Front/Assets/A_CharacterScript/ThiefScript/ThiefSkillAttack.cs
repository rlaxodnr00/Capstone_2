using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public enum ThiefSkillType { ThrowingDagger, SmokeBomb }

[RequireComponent(typeof(PhotonView))]
public class ThiefSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사/설치 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트

    [Header("프리팹 (Resources 폴더)")]
    public string daggerPrefabName;           // Resources 폴더의 단검 투사체 프리팹 이름
    public string bombPrefabName;             // Resources 폴더의 연막탄(연막 이펙트/프리팹) 이름

    [Header("스킬 설정")]
    public int basicAttackAPCost = 10; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 100, 250 }; // 스킬별 AP 소모량 (단검, 연막순)
    public float daggerLaunchForce = 20f;     // 단검 투사체의 속도
    public float revertDelay = 0.2f;          // 스킬 비주얼 유지 시간
    public bool invertFacingDirection = false; // true로 설정 시, 캐릭터 방향과 반대로 발사
    public float skillCooldown = 3f;          // 스킬 쿨다운
    public float minFireInterval = 0.1f;      // 연사 방지 최소 간격

    // 근접 기본 공격 설정
    [Header("근접 기본 공격")]
    public int minMeleeDamage = 15;           // 최소 근접 데미지
    public int maxMeleeDamage = 40;           // 최대 근접 데미지
    public float minMeleeRange = 1.0f;        // 최소 근접 사거리
    public float maxMeleeRange = 2.5f;        // 최대 근접 사거리
    public Vector2 meleeHitOffset = new Vector2(0.7f, 0f); // 캐릭터 앞쪽 오프셋

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource; // 인스펙터에서 할당하거나 Awake에서 GetComponent
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 투척 단검, 연막탄 순


    private bool _skillActive;
    private float _lastFireTime;
    private bool _coolingDown;

    // 공격 흐름 제어용 변수
    private bool isWaitingForFlow = false;

    // 발사 타이밍 조절을 위한 임시 저장 변수
    private bool isAttackPending = false;
    private bool isPendingAttackSkill = false;
    private int pendingSkillIndex = -1;
    private float pendingAngle = 0f;
    private float pendingPower = 0f;

    private Animator animator;
    private PhotonView photonView;
    private ThiefSkillType _currentSkill = ThiefSkillType.ThrowingDagger;
    public ThiefSkillType CurrentSkill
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
        photonView = GetComponent<PhotonView>();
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
        if (endedCharacter == gameObject && photonView != null && photonView.IsMine)
        {
            // [추가] 턴 종료 시 공격 대기 상태를 리셋
            if (isAttackPending)
            {
                Debug.Log("[ThiefSkillAttack] 턴 종료로 인해 공격 대기 상태를 리셋합니다.");
                isAttackPending = false;
                isPendingAttackSkill = false;
                pendingSkillIndex = -1;
            }
        }
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "투척 단검", "연막탄" };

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
        PerformAttack(false, 0);
    }

    public void ExecuteBasicAttack(float angle, float power)
    {
        if (isAttackPending)
        {
            Debug.LogWarning("[ThiefSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        // 공격 정보를 저장만 합니다.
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
            Debug.LogWarning("[ThiefSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
            return;
        }
        
        // 공격 정보를 저장만 합니다.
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
        if (!photonView.IsMine) return; // 소유자만 실행
        
        if (!isAttackPending)
        {
            Debug.LogWarning("[ThiefSkillAttack] FireProjectileNow 호출되었지만 isAttackPending이 false입니다.");
            return;
        }

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir;

        if (isPendingAttackSkill)
        {
            var skillType = (ThiefSkillType)pendingSkillIndex;
            if (skillType == ThiefSkillType.ThrowingDagger) 
                photonView.RPC(nameof(UseThrowingDaggerRPC), RpcTarget.All, dirSign, pendingAngle, pendingPower);
            else if (skillType == ThiefSkillType.SmokeBomb) // [수정] GroundBomb으로 취급, 각도와 파워 전달
                photonView.RPC(nameof(UseSmokeBombRPC), RpcTarget.All, pendingAngle, pendingPower);
        }
        else // 기본 공격 -> 근접 공격 로직 직접 실행
        {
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

    public bool IsRangedAttack(bool isSkill, int skillIndex) // [수정] 모든 공격이 각도/파워 조절 UI를 사용하도록 변경
    {
        return true;
    }
    #endregion

    private void PerformAttack(bool isSkill, int skillIndex)
    {
        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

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
        // SkillUIManager가 AttackFlow를 관리하므로, 이 메서드의 내용은 비워둡니다.
        Debug.LogWarning("PerformAttack is called, but it should be handled by SkillUIManager.");
    }

    [PunRPC]
    private void UseThrowingDaggerRPC(float dirSign, float angleDeg, float power)
    {
        // 투사체 생성은 발사한 클라이언트(소유자)만 담당합니다.
        if (photonView.IsMine && !string.IsNullOrEmpty(daggerPrefabName) && firePoint)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad) * dirSign, Mathf.Sin(rad));
            Vector2 velocity = dir * daggerLaunchForce;

            var go = PhotonNetwork.Instantiate(daggerPrefabName, firePoint.position, firePoint.rotation);
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = velocity;
            }
            // 투사체 스크립트가 있다면 해당 스크립트로 데미지 전달 로직을 유지하세요.
        }
    }

    [PunRPC]
    private void UseSmokeBombRPC(float angle, float power)
    {
        // 연막탄 설치/생성은 요청한 클라이언트(소유자)만 담당합니다.
        if (photonView.IsMine && !string.IsNullOrEmpty(bombPrefabName) && firePoint)
        {
            // [수정] GroundBomb으로 취급하여 데미지와 지속 턴 정보를 넘겨줍니다.
            int damage = Mathf.RoundToInt(Mathf.Lerp(20, 50, power)); // 파워에 따라 데미지 조절 (기존 로직 유지)
            int turns = Mathf.RoundToInt(Mathf.Lerp(1, 3, angle / 90f)); // 각도에 따라 1~3턴 지속

            // GroundBomb.cs가 InstantiationData에서 {damage, turns}를 받을 수 있도록 수정해야 합니다.
            object[] instantiationData = { damage, turns };
            PhotonNetwork.Instantiate(bombPrefabName, firePoint.position, Quaternion.identity, 0, instantiationData);
        }
    }

    /// <summary>
    /// 근접 공격 판정 및 데미지 적용 로직 (소유자 클라이언트에서만 실행)
    /// </summary>
    private void ApplyMeleeAttack(float angle, float power)
    {
        if (!photonView.IsMine) return;

        // 공격 시점에 자신의 레이어를 확인하고 상대팀 레이어를 공격 대상으로 설정
        int myLayer = gameObject.layer;
        string myLayerName = LayerMask.LayerToName(myLayer);
        LayerMask targetLayer = 0;

        if (myLayerName == "BlueTeam")
        {
            targetLayer = LayerMask.GetMask("RedTeam");
        }
        else if (myLayerName == "RedTeam")
        {
            targetLayer = LayerMask.GetMask("BlueTeam");
        }

        // 각도와 파워에 따라 사거리와 데미지를 조절
        float currentMeleeRange = Mathf.Lerp(minMeleeRange, maxMeleeRange, angle / 90f);
        int currentMeleeDamage = Mathf.RoundToInt(Mathf.Lerp(minMeleeDamage, maxMeleeDamage, power));

        // 캐릭터의 현재 방향에 따라 공격 판정 위치를 조정
        Vector3 center = transform.position + new Vector3(
            (transform.localScale.x < 0 ? -meleeHitOffset.x : meleeHitOffset.x), meleeHitOffset.y, 0f);

        // 지정된 범위 내의 모든 Collider2D를 감지
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, currentMeleeRange, targetLayer);
        var damaged = new HashSet<GameObject>();

        foreach (var col in hits)
        {
            var enemyCombat = col.GetComponent<CharacterCombat>();
            if (enemyCombat != null)
            {
                enemyCombat.RequestTakeDamage(currentMeleeDamage, photonView);
            }
        }
        Debug.Log($"도적 기본 공격: {hits.Length}명의 적에게 {currentMeleeDamage} 데미지 적용 (사거리: {currentMeleeRange:F2}).");
    }

    private IEnumerator Co_Cooldown(float seconds)
    {
        _coolingDown = true;
        yield return new WaitForSeconds(seconds);
        _coolingDown = false;
    }
    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    private IEnumerator WaitForAttackAnimationAndFire()
    {
        if (!photonView.IsMine)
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
                Debug.LogWarning("[ThiefSkillAttack] Attack 애니메이션 시작 타임아웃. 공격을 강제로 실행합니다.");
                if (isAttackPending)
                {
                    FireProjectileNow();
                }
                yield break;
            }
            yield return null;
        }

        // 사운드 재생 시점
        if (isPendingAttackSkill)
        {
            photonView.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
        }
        else
        {
            photonView.RPC(nameof(PlayBasicAttackSoundRPC), RpcTarget.All);
        }

        // 애니메이션 절반 지점까지 대기
        elapsed = 0f;
        timeout = 2f;
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") && 
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeout)
            {
                Debug.LogWarning("[ThiefSkillAttack] Attack 애니메이션 재생 타임아웃. 공격을 강제로 실행합니다.");
                break;
            }
            yield return null;
        }

        // 발사
        if (isAttackPending)
        {
            FireProjectileNow();
        }
        else
        {
            Debug.LogWarning("[ThiefSkillAttack] isAttackPending이 false입니다. 공격을 취소합니다.");
        }
    }

    [PunRPC]
    private void PlayBasicAttackSoundRPC()
    {
        PlaySound(basicAttackSound);
    }

    [PunRPC]
    private void PlaySkillSoundRPC(int skillIndex)
    {
        if (skillIndex >= 0 && skillIndex < skillSounds.Length)
            PlaySound(skillSounds[skillIndex]);
    }
}
