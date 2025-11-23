using System.Collections;
using UnityEngine;
using Photon.Pun;

public enum ThiefSkillType { ThrowingDagger, AmbushBomb }

[RequireComponent(typeof(PhotonView))]
public class ThiefSkillAttack : MonoBehaviour, ICharacterSkill
{
    [Header("참조")]
    public Transform firePoint;               // 발사/설치 기준 위치
    public CharacterAP characterAP;           // AP 관리 컴포넌트

    [Header("프리팹")]
    public string daggerPrefabName;           // [수정] Resources 폴더의 단검 투사체 프리팹 이름
    public string bombPrefabName;             // [수정] Resources 폴더의 기습 폭탄 프리팹 이름

    [Header("스킬 설정")]
    public int basicAttackAPCost = 10; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 100, 250 }; // 스킬별 AP 소모량 (단검, 폭탄 순)
    public float daggerLaunchForce = 20f;     // 단검 투사체의 속도
    public float revertDelay = 0.2f;          // 스킬 비주얼 유지 시간
    public bool invertFacingDirection = false; // true로 설정 시, 캐릭터 방향과 반대로 발사
    public float skillCooldown = 3f;          // 스킬 쿨다운
    public float minFireInterval = 0.1f;      // 연사 방지 최소 간격

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource; // 인스펙터에서 할당하거나 Awake에서 GetComponent
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 투척 단검, 기습 폭탄 순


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
    private PhotonView pv;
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
        pv = GetComponent<PhotonView>();
    }

    #region ICharacterSkill 구현

    public string[] GetSkillNames() => new[] { "투척 단검", "기습 폭탄" };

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
        if (!isAttackPending) return;

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir;

        if (isPendingAttackSkill)
        {
            var skillType = (ThiefSkillType)pendingSkillIndex;
            if (skillType == ThiefSkillType.ThrowingDagger) 
                pv.RPC(nameof(UseThrowingDaggerRPC), RpcTarget.All, dirSign, pendingAngle, pendingPower);
            else if (skillType == ThiefSkillType.AmbushBomb)
                pv.RPC(nameof(UseAmbushBombRPC), RpcTarget.All, pendingPower);
        }
        else // 기본 공격
        {
            pv.RPC(nameof(UseThrowingDaggerRPC), RpcTarget.All, dirSign, pendingAngle, pendingPower);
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
            // 도적의 기본 공격은 원거리(단검 투척)입니다.
            return true;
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
            isRanged = true; // 기본 공격은 단검 투척이므로 원거리
        }

        float baseDir = transform.localScale.x < 0 ? 1f : -1f;
        float dirSign = invertFacingDirection ? -baseDir : baseDir; // 오른쪽이 +1

        isWaitingForFlow = true;
        AttackFlowManager.Instance.StartFlow(this, transform, isRanged, (angle, power) =>
        {
            // AP 소모
            // [수정] AP 소모는 SkillUIManager에서 처리하므로 여기서는 제거합니다.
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
        if (pv.IsMine && !string.IsNullOrEmpty(daggerPrefabName) && firePoint)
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
            // TODO: DaggerProjectile이 있다면 Launch 함수 호출 (예: proj.Launch(velocity, gameObject))
        }
    }

    [PunRPC]
    private void UseAmbushBombRPC(float power)
    {
        // 폭탄 설치는 요청한 클라이언트(소유자)만 담당합니다.
        if (pv.IsMine && !string.IsNullOrEmpty(bombPrefabName) && firePoint)
        {
            // 땅에 설치하는 느낌으로 firePoint 위치에 생성
            var go = PhotonNetwork.Instantiate(bombPrefabName, firePoint.position, Quaternion.identity);

            // (선택) 폭탄에 설치자 정보를 넘겨주어, 설치자는 피해를 입지 않도록 할 수 있습니다.
            // var bomb = go.GetComponent<AmbushBomb>();
            // if (bomb) bomb.SetOwner(gameObject);
        }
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
        // GetCurrentAnimatorStateInfo(0)의 0은 첫 번째 레이어를 의미합니다.
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("attack"))
        {
            yield return null;
        }

        // [수정] 사운드 재생 시점을 'attack' 애니메이션 시작 지점으로 변경합니다.
        if (isPendingAttackSkill)
        {
            pv.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
        }
        else
        {
            pv.RPC(nameof(PlayBasicAttackSoundRPC), RpcTarget.All);
        }

        // 'Attack' 상태로 들어왔으므로, 애니메이션이 절반 재생될 때까지 기다립니다.
        // normalizedTime은 루프를 포함하므로 소수점 부분만 사용합니다.
        while (animator.GetCurrentAnimatorStateInfo(0).IsName("attack") && 
               (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1) < 0.5f)
        {
            yield return null;
        }

        // 발사 조건이 충족되면 발사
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
