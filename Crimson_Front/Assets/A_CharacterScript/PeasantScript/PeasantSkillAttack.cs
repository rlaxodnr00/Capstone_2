using UnityEngine;
using System.Collections;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    // 멀티샷 패턴 (현재는 Parallel만 사용 중)
    public enum MultiMode { Parallel, Fan, Burst }
    private enum AttackType { Basic, MultiShot, SnipeShot }

    [Header("공통")]
    public string arrowPrefabName; // [수정] Resources 폴더에 있는 화살 프리팹 이름
    public Transform firePoint;
    public CharacterAP characterAP; // AP 관리 컴포넌트

    [Header("UI (아이콘)")]
    public Sprite basicAttackIcon;
    public Sprite[] skillIcons;

    [Header("사운드")]
    public AudioSource audioSource; // 인스펙터에서 할당하거나 Awake에서 GetComponent
    public AudioClip basicAttackSound;
    public AudioClip[] skillSounds; // 다발 화살, 저격 화살 순

    [Header("수치")]
    public float shootForce = 12f;
    public int basicAttackAPCost = 20; // 기본 공격 AP 소모량
    public int[] skillAPCosts = new int[] { 180, 300 }; // 스킬별 AP 소모량 (다발 화살, 저격 화살 순)
    public float upwardBias = 2f;
    public float arrowLife  = 5f;

    [Header("상태")]
    public PeasantSkillType currentSkill = PeasantSkillType.MultiShot;
    public bool skillActive = false;

    // 중복 발사 안전장치(애니 재평가 등)
    private float lastFireTime = -999f;
    private const float minFireInterval = 0.08f;

    // ⬇ 멀티샷 상세 설정
    [Header("다발 화살 설정")]
    public MultiMode multiMode = MultiMode.Fan;
    [Tooltip("Fan 퍼짐 각도(도) / Burst 좌우 변주 각도(도)")]
    public float multiSpreadDeg = 15f;
    [Tooltip("Parallel 모드에서 시작 Y 오프셋(라인 간격)")]
    public float laneOffsetY = 0.25f;
    [Tooltip("Burst 모드에서 발사 간 딜레이(초)")]
    public float burstDelay = 0.08f;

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
        if (!isAttackPending) return;

        float dir = (transform.localScale.x < 0) ? 1f : -1f;

        if (isPendingAttackSkill) // 스킬 공격
        {
            // [수정] RPC를 통해 모든 클라이언트에서 사운드를 재생합니다.
            pv.RPC(nameof(PlaySkillSoundRPC), RpcTarget.All, pendingSkillIndex);
            var skillType = (PeasantSkillType)pendingSkillIndex;
            if (skillType == PeasantSkillType.MultiShot) ApplyManualAimParallel(pendingAngle, pendingPower, dir);
            else if (skillType == PeasantSkillType.SnipeShot) ApplyManualAimSnipe(pendingAngle, pendingPower, dir);
        } else // 기본 공격
        {
            pv.RPC(nameof(PlayBasicAttackSoundRPC), RpcTarget.All);
            ApplyManualAimBasic(pendingAngle, pendingPower, dir);
        }

        isAttackPending = false; // 발사 완료
    }

    private void PerformAttack(bool isSkill, int skillIndex)
    {
        if (Time.time - lastFireTime < minFireInterval) return;
        lastFireTime = Time.time;

        if (string.IsNullOrEmpty(arrowPrefabName) || !firePoint) return;

        // 공격 흐름이 진행 중이면 새 공격을 시작하지 않음
        if (isWaitingForFlow)
        {
            Debug.Log("이미 다른 공격이 진행 중입니다.");
            return;
        }

        float dir = (transform.localScale.x < 0) ? 1f : -1f;

        // 이미 공격 흐름이 진행 중이면 입력을 무시합니다.
        if (isWaitingForFlow) return;

        // AP 확인
        int requiredAP = isSkill ? GetSkillAPCost(skillIndex) : basicAttackAPCost;
        if (characterAP != null && !characterAP.HasEnoughAP(requiredAP))
        {
            Debug.Log($"AP가 부족하여 공격할 수 없습니다.");
            return;
        }

        // 공격 종류 결정
        bool isRanged = true; // 농부는 모든 공격이 원거리
        if (isSkill)
        {
            // skillIndex를 PeasantSkillType으로 변환
            currentSkill = (PeasantSkillType)skillIndex;
            attackToPerform = (currentSkill == PeasantSkillType.MultiShot) ? AttackType.MultiShot : AttackType.SnipeShot;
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

    public string[] GetSkillNames() => new[] { "다발 화살", "저격 화살" };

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
        // 농부는 기본 공격과 모든 스킬이 원거리입니다.
        return true;
    }

    /// <summary>각도/파워/방향을 수동 적용해 기본 한 발</summary>
    private void ApplyManualAimBasic(float angleDeg, float power, float dirSign)
    {
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
        SpawnArrow(v, ArrowType.Normal);
    }

    /// <summary>각도/파워/방향을 수동 적용해 평행 3줄 발사</summary>
    private void ApplyManualAimParallel(float angleDeg, float power, float dirSign)
    {
        Vector2 baseV = DirFromAngle(angleDeg, dirSign) * (shootForce * Mathf.Clamp01(power));
 
        // [수정] firePoint의 로컬 좌표 기준 오프셋을 계산하고 월드 좌표로 변환합니다.
        Vector3 centerPos = firePoint.position;
        Vector3 upPos = firePoint.TransformPoint(new Vector3(0f, laneOffsetY, 0f));
        Vector3 downPos = firePoint.TransformPoint(new Vector3(0f, -laneOffsetY, 0f));
 
        SpawnArrowFrom(centerPos, baseV, ArrowType.Normal);
        SpawnArrowFrom(upPos, baseV, ArrowType.Normal);
        SpawnArrowFrom(downPos, baseV, ArrowType.Normal);
    }

    /// <summary>각도/파워/방향을 수동 적용해 저격 한 발(직선 강조)</summary>
    private void ApplyManualAimSnipe(float angleDeg, float power, float dirSign)
    {
        Vector2 v = DirFromAngle(angleDeg, dirSign) * (shootForce * 1.6f * Mathf.Clamp01(power));
        SpawnArrow(v, ArrowType.Snipe);
    }

    /// <summary>각도(도)와 좌/우 방향부호로 단위 방향 벡터</summary>
    private Vector2 DirFromAngle(float angleDeg, float dirSign)
    {
        float rad = angleDeg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * Mathf.Sign(dirSign), Mathf.Sin(rad));
    }

    // ===== Spawn 유틸 =====

    private void SpawnArrow(Vector2 velocity, ArrowType type)
    {
        // [수정] 화살 생성은 발사한 클라이언트(소유자)만 담당합니다.
        if (pv.IsMine)
        {
            var go = PhotonNetwork.Instantiate(arrowPrefabName, firePoint.position, Quaternion.identity);
            var proj = go.GetComponent<ArrowProjectile>();
            if (!proj) { Debug.LogWarning("[Skill] ArrowProjectile missing on prefab!"); return; }

            proj.arrowType = type;
            proj.SetLifeTime(arrowLife);
            proj.SetDamageMultiplier(pendingPower);
            proj.Launch(velocity, gameObject);
        }
    }

    private void SpawnArrowFrom(Vector3 position, Vector2 velocity, ArrowType type)
    {
        // [수정] 화살 생성은 발사한 클라이언트(소유자)만 담당합니다.
        if (pv.IsMine)
        {
            var go = PhotonNetwork.Instantiate(arrowPrefabName, position, Quaternion.identity);
            var proj = go.GetComponent<ArrowProjectile>();
            if (!proj) { Debug.LogWarning("[Skill] ArrowProjectile missing on prefab!"); return; }

            proj.arrowType = type;
            proj.SetLifeTime(arrowLife);
            proj.SetDamageMultiplier(pendingPower);
            proj.Launch(velocity, gameObject);
        }
    }

    [PunRPC]
    private void PlayBasicAttackSoundRPC()
    {
        PlaySound(basicAttackSound);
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
    private void PlaySkillSoundRPC(int skillIndex)
    {
        if (skillIndex >= 0 && skillIndex < skillSounds.Length)
            PlaySound(skillSounds[skillIndex]);
    }
}
