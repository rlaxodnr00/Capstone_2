using System.Collections;
using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

public enum SoldierSkillType { FrontlineCharge, DestructionHammer }

[RequireComponent(typeof(PhotonView))]
public class SoldierSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;
    public CharacterAP characterAP;
    public LayerMask targetLayer;

    [Header("프리팹 (Resources 폴더)")]
    public string hammerPrefabName; // 파괴의 망치 투사체 프리팹 이름

    [Header("스킬 설정")]
    public int basicAttackAPCost = 100;
    public int[] skillAPCosts = new int[] { 200, 420 }; // 전투의 함성, 파괴의 망치 순

    [Header("근접 기본 공격")]
    public int minMeleeDamage = 12;
    public int maxMeleeDamage = 24;
    public float minMeleeRange = 1.0f;
    public float maxMeleeRange = 2.5f;
    public Vector2 meleeHitOffset = new Vector2(0.7f, 0f);

    [Header("전투의 함성 (스킬 1)")]
    public float minPushDistance = 4f;
    public float maxPushDistance = 8f;
    public int minChargeDamage = 20;
    public int maxChargeDamage = 40;
    public float chargeRadius = 3f;
    public string shockwaveEffectPrefabName; // Resources 폴더의 충격파 이펙트 프리팹 이름

    [Header("파괴의 망치 (스킬 2)")]
    public float minHammerRange = 2f; // 최소 사거리 (수정)
    public float maxHammerRange = 3f; // 최대 사거리 (수정)
    public float minExplosionRadius = 2f; // 최소 폭발 범위
    public float maxExplosionRadius = 4f; // 최대 폭발 범위
    public int minHammerDamage = 37;
    public int maxHammerDamage = 74;
    public string hammerExplosionEffectPrefabName; // Resources 폴더의 폭발 이펙트 프리팹 이름

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource;
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 전투의 함성, 파괴의 망치 순

    private bool isAttackPending = false;
    private bool isPendingAttackSkill = false;
    private int pendingSkillIndex = -1;
    private float pendingAngle = 0f;
    private float pendingPower = 0f;

    private Animator animator;
    private PhotonView pv;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        pv = GetComponent<PhotonView>();
        if (characterAP == null) characterAP = GetComponent<CharacterAP>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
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
                Debug.Log("[SoldierSkillAttack] 턴 종료로 인해 공격 대기 상태를 리셋합니다.");
                isAttackPending = false;
                isPendingAttackSkill = false;
                pendingSkillIndex = -1;
            }
        }
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "전투의 함성", "파괴의 망치" };
    public Sprite GetBasicAttackIcon() => basicAttackIcon;
    public Sprite[] GetSkillIcons() => skillIcons;
    public int GetBasicAttackAPCost() => basicAttackAPCost;
    public int GetSkillAPCost(int skillIndex)
    {
        if (skillIndex < 0 || skillIndex >= skillAPCosts.Length) return 0;
        return skillAPCosts[skillIndex];
    }

    public void ExecuteBasicAttack() { /* 사용 안 함 */ }
    public void ExecuteSkill(int skillIndex) { /* 사용 안 함 */ }

    public void ExecuteBasicAttack(float angle, float power)
    {
        if (isAttackPending)
        {
            Debug.LogWarning("[SoldierSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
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

    public void ExecuteSkill(int skillIndex, float angle, float power)
    {
        if (isAttackPending)
        {
            Debug.LogWarning("[SoldierSkillAttack] 이미 공격이 진행 중입니다. 새 공격을 무시합니다.");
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

    public bool IsRangedAttack(bool isSkill, int skillIndex)
    {
        return true; // 모든 공격이 각도/파워 조절 UI를 사용
    }

    public void FireProjectileNow()
    {
        if (!pv.IsMine) return; // 소유자만 실행
        
        if (!isAttackPending)
        {
            Debug.LogWarning("[SoldierSkillAttack] FireProjectileNow 호출되었지만 isAttackPending이 false입니다.");
            return;
        }

        if (isPendingAttackSkill)
        {
            var skillType = (SoldierSkillType)pendingSkillIndex;
            if (skillType == SoldierSkillType.FrontlineCharge)
            {
                pv.RPC(nameof(UseFrontlineChargeRPC), RpcTarget.All, pendingAngle, pendingPower);
            }
            else if (skillType == SoldierSkillType.DestructionHammer)
            {
                pv.RPC(nameof(UseDestructionHammerRPC), RpcTarget.All, pendingAngle, pendingPower);
            }
        }
        else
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

    #endregion

    private void ApplyMeleeAttack(float angle, float power)
    {
        if (!pv.IsMine) return;
        int currentMeleeDamage = Mathf.RoundToInt(Mathf.Lerp(minMeleeDamage, maxMeleeDamage, power));

        // [수정] 공격 방향을 localScale 대신 조준 각도(angle)로 계산합니다.
        // angle이 90도 이상이면 왼쪽(-1), 미만이면 오른쪽(1)을 보도록 합니다.
        float direction = (angle >= 90) ? -1.0f : 1.0f;
        Vector3 center = transform.position + new Vector3(meleeHitOffset.x * direction, meleeHitOffset.y, 0f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, Mathf.Lerp(minMeleeRange, maxMeleeRange, power)); // 사거리는 power에 비례하도록 수정

        foreach (var col in hits)
        {
            var enemyCombat = col.GetComponent<CharacterCombat>();
            if (enemyCombat != null)
            {
                enemyCombat.RequestTakeDamage(currentMeleeDamage, pv);
            }
        }
        Debug.Log($"솔저 기본 공격: {hits.Length}명의 적에게 {currentMeleeDamage} 데미지 적용.");
    }

    [PunRPC]
    private void UseFrontlineChargeRPC(float angle, float power)
    {
        // 이펙트 생성
        if (!string.IsNullOrEmpty(shockwaveEffectPrefabName))
        {
            PhotonNetwork.Instantiate(shockwaveEffectPrefabName, firePoint.position, Quaternion.identity);
        }

        // 소유자 클라이언트에서만 물리 효과와 데미지 처리
        if (pv.IsMine)
        {
            float pushDistance = Mathf.Lerp(minPushDistance, maxPushDistance, angle / 90f);
            int damage = Mathf.RoundToInt(Mathf.Lerp(minChargeDamage, maxChargeDamage, power));
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, chargeRadius);
            foreach (var hit in hits)
            {
                var enemyCombat = hit.GetComponent<CharacterCombat>();
                if (enemyCombat != null)
                {
                    enemyCombat.RequestTakeDamage(damage, pv);
                }

                var rb = hit.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    Vector2 pushDirection = (hit.transform.position - transform.position).normalized;
                    rb.AddForce(pushDirection * pushDistance, ForceMode2D.Impulse);
                }
            }
        }
    }

    [PunRPC]
    private void UseDestructionHammerRPC(float angle, float power)
    {
        // 소유자 클라이언트에서만 데미지 및 물리 효과 처리
        if (pv.IsMine)
        {
            // 각도는 사거리, 파워는 폭발 범위와 데미지에 영향을 줍니다.
            float attackRange = Mathf.Lerp(minHammerRange, maxHammerRange, angle / 90f);
            float explosionRadius = Mathf.Lerp(minExplosionRadius, maxExplosionRadius, power);
            int damage = Mathf.RoundToInt(Mathf.Lerp(minHammerDamage, maxHammerDamage, power));

            // [수정] 공격 방향을 localScale 대신 조준 각도(angle)로 계산합니다.
            // angle이 90도 이상이면 왼쪽(-1), 미만이면 오른쪽(1)을 보도록 합니다.
            float direction = (angle >= 90) ? -1.0f : 1.0f;
            // 공격의 중심 위치를 캐릭터 전방으로 설정합니다. (오른쪽이 기본 방향이므로 direction에 -1을 곱함)
            Vector3 attackCenter = transform.position + new Vector3(attackRange * direction * -1, 0, 0);

            // 모든 클라이언트에게 폭발 이펙트 생성 RPC를 호출합니다.
            if (!string.IsNullOrEmpty(hammerExplosionEffectPrefabName))
            {
                PhotonNetwork.Instantiate(hammerExplosionEffectPrefabName, attackCenter, Quaternion.identity);
            }
            Collider2D[] hits = Physics2D.OverlapCircleAll(attackCenter, explosionRadius);
            foreach (var hit in hits)
            {
                var enemyCombat = hit.GetComponent<CharacterCombat>();
                if (enemyCombat != null)
                {
                    enemyCombat.RequestTakeDamage(damage, pv);
                }
            }

            Debug.Log($"파괴의 망치: {attackCenter} 위치에서 {hits.Length}명의 적에게 {damage} 데미지 적용 (사거리: {attackRange}, 폭발범위: {explosionRadius})");
        }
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
                Debug.LogWarning("[SoldierSkillAttack] Attack 애니메이션 시작 타임아웃. 공격을 강제로 실행합니다.");
                if (isAttackPending)
                {
                    FireProjectileNow();
                }
                yield break;
            }
            yield return null;
        }

        if (isPendingAttackSkill) pv.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
        else pv.RPC(nameof(PlayBasicAttackSoundRPC), RpcTarget.All);

        elapsed = 0f;
        timeout = 2f;
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") && (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            elapsed += Time.deltaTime;
            if (elapsed >= timeout)
            {
                Debug.LogWarning("[SoldierSkillAttack] Attack 애니메이션 재생 타임아웃. 공격을 강제로 실행합니다.");
                break;
            }
            yield return null;
        }

        if (isAttackPending)
        {
            FireProjectileNow();
        }
        else
        {
            Debug.LogWarning("[SoldierSkillAttack] isAttackPending이 false입니다. 공격을 취소합니다.");
        }
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    [PunRPC]
    private void PlayBasicAttackSoundRPC() => PlaySound(basicAttackSound);

    [PunRPC]
    private void PlaySkillSoundRPC(int skillIndex)
    {
        if (skillIndex >= 0 && skillIndex < skillSounds.Length)
            PlaySound(skillSounds[skillIndex]);
    }
}
