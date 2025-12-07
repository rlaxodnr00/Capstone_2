using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

public enum ThiefSkillType { ThrowingDagger, SmokeBomb }

[RequireComponent(typeof(PhotonView))]
public class ThiefSkillAttack : MonoBehaviourPun, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사/설치 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트

    [Header("프리팹")]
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
    [Header("근접 기본공격")]
    public int meleeDamage = 25;              // 기본 근접 데미지
    public float meleeRange = 1.2f;           // 앞쪽 중심까지 거리
    public float meleeRadius = 0.6f;          // 반경(OverlapCircle 사용)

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
        // photonView는 MonoBehaviourPun에서 제공됩니다.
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
        // 공격 정보를 저장만 합니다.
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
        // 공격 정보를 저장만 합니다.
        isAttackPending = true;
        isPendingAttackSkill = true;
        pendingSkillIndex = skillIndex;
        pendingAngle = angle;
        pendingPower = power;
        StartCoroutine(WaitForAttackAnimationAndFire());
    }

    public void FireProjectileNow()
    {
        if (!isAttackPending) return;

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir;

        if (isPendingAttackSkill)
        {
            var skillType = (ThiefSkillType)pendingSkillIndex;
            if (skillType == ThiefSkillType.ThrowingDagger) 
                photonView.RPC(nameof(UseThrowingDaggerRPC), RpcTarget.All, dirSign, pendingAngle, pendingPower);
            else if (skillType == ThiefSkillType.SmokeBomb)
                photonView.RPC(nameof(UseSmokeBombRPC), RpcTarget.All, pendingPower);
        }
        else // 기본 공격 -> 근접 공격 RPC 호출
        {
            photonView.RPC(nameof(UseMeleeAttackRPC), RpcTarget.All, dirSign);
        }

        isAttackPending = false; // 발사 완료
    }

    public bool IsRangedAttack(bool isSkill, int skillIndex)
    {
        if (isSkill)
        {
            // 스킬의 경우, '투척 단검'만 원거리입니다.
            return (ThiefSkillType)skillIndex == ThiefSkillType.ThrowingDagger;
        }
        else
        {
            // 도적의 기본 공격은 근접으로 변경됨
            return false;
        }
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

        // 공격 종류 결정
        bool isRanged;
        if (isSkill)
        {
            _currentSkill = (ThiefSkillType)skillIndex;
            isRanged = (_currentSkill == ThiefSkillType.ThrowingDagger);
        }
        else
        {
            isRanged = false; // 기본 공격은 근접으로 변경
        }

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir; // 오른쪽이 +1

        isWaitingForFlow = true;
        AttackFlowManager.Instance.StartFlow(this, transform, isRanged, (angle, power) =>
        {
            // AP 소모는 외부 핸들링(예: SkillUIManager)에서 처리한다고 가정
            if (isSkill) ExecuteSkill(skillIndex, angle, power); // 공격 정보 저장
            else ExecuteBasicAttack(angle, power); // 공격 정보 저장

            isWaitingForFlow = false;
            if (skillCooldown > 0f) StartCoroutine(Co_Cooldown(skillCooldown));
        });
    }

    [PunRPC]
    private void UseThrowingDaggerRPC(float dirSign, float angleDeg, float power)
    {
        // 투사체 생성은 발사한 클라이언트(소유자)만 담당합니다.
        if (photonView.IsMine && !string.IsNullOrEmpty(daggerPrefabName) && firePoint)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(rad) * dirSign, Mathf.Sin(rad));
            Vector2 velocity = dir * (daggerLaunchForce * Mathf.Clamp01(power));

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
    private void UseSmokeBombRPC(float power)
    {
        // 연막탄 설치/생성은 요청한 클라이언트(소유자)만 담당합니다.
        if (photonView.IsMine && !string.IsNullOrEmpty(bombPrefabName) && firePoint)
        {
            // 연막 프리팹은 연막영역(SmokeArea) 컴포넌트를 포함하도록 구성하세요.
            var go = PhotonNetwork.Instantiate(bombPrefabName, firePoint.position, Quaternion.identity);

            // (선택) 던지는 물리 효과를 원하면 프리팹에 Rigidbody2D 를 넣고 여기에서 힘을 주는 로직을 추가하세요.
            // 예: var rb = go.GetComponent<Rigidbody2D>(); if (rb) rb.AddForce(...);
        }
    }

    [PunRPC]
    private void UseMeleeAttackRPC(float dirSign)
    {
        // 근접 데미지 적용은 소유자(공격자)만 수행하도록 합니다.
        if (!photonView.IsMine) return;
        if (firePoint == null) return;

        // 앞쪽 중심 위치 계산
        Vector2 center = (Vector2)firePoint.position + new Vector2(dirSign * meleeRange * 0.5f, 0f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, meleeRadius);
        var damaged = new HashSet<GameObject>();
        foreach (var col in hits)
        {
            if (col == null) continue;
            var go = col.gameObject;
            if (go == gameObject) continue; // 자기 자신 무시
            if (damaged.Contains(go)) continue;
            damaged.Add(go);

            // SendMessage를 통해 데미지 함수 호출(호환성 목적).
            // 대상의 체력 스크립트가 TakeDamage(int) 등을 구현하고 있어야 실제로 피해가 들어갑니다.
            try
            {
                // 연막 내 효과를 반영해서 들어가는 피해량을 계산
                int finalDamage = meleeDamage;
                float adjusted = SmokeArea.ModifyIncomingDamage(go, (float)finalDamage);
                finalDamage = Mathf.Max(0, Mathf.RoundToInt(adjusted));

                go.SendMessage("TakeDamage", finalDamage, SendMessageOptions.DontRequireReceiver);
                // 디버그용 로그(필요시 활성화)
                // Debug.Log($"Melee hit {go.name} for {finalDamage}");
            }
            catch
            {
                // SendMessage는 DontRequireReceiver 이므로 예외는 발생하지 않아야 합니다.
            }
        }

        // 근접 공격 사운드
        photonView.RPC(nameof(PlayBasicAttackSoundRPC), RpcTarget.All);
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
        // 'Attack' 상태로 전환될 때까지 기다립니다.
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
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
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") && 
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            yield return null;
        }

        // 발사
        if (animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
            FireProjectileNow();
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
