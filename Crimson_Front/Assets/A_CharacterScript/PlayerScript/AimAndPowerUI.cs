// Assets/SharedUI/AimAndPowerUI.cs
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;


public class AimAndPowerUI : MonoBehaviour
{
    public static AimAndPowerUI Instance { get; private set; }

    [Header("참조 (UI)")]
    public RectTransform panelRoot;          // 통째로 켰다 끄는 Panel (비활성 시작)
    public Image angleArc;                   // 부채꼴 이미지(UGUI Image: Filled/Radial360)
    public RectTransform arrow;              // 화살표(삼각 아이콘 등, Z 회전)
    public Slider powerSlider;               // Min=0.5, Max=1.0
    public TextMeshProUGUI hintText;         // "Enter: 확정" 등 안내

    [Header("각도 설정")]
    public float minAngleDeg = 10f;
    public float maxAngleDeg = 70f;
    public float arrowSweepSpeed = 1.0f;     // 각도 왕복 속도 (커질수록 빨라짐)

    [Header("파워 설정")]
    public float minPower = 0.5f;
    public float maxPower = 1.0f;
    public float powerPingPongSpeed = 1.5f;  // 파워 핑퐁 속도

    // 내부 상태
    bool active = false;
    bool aiming = false;
    bool powering = false;

    float currentAngleDeg = 45f;
    float facingSign = 1f;                   // +1 오른쪽 / -1 왼쪽
    float angleT = 0f;                       // 0~1(사인파 기반 왕복)
    float powerT = 0f;

    Transform firePoint;
    Animator targetAnimator;
    CharacterCombat targetCombat;
    private CommonAttackInput attackInput; // [추가] RPC 호출을 위해 공격 입력 스크립트 참조

    // 외부에서 값 읽기
    public static bool Active => Instance && Instance.active;
    public static float AngleDeg => Instance ? Instance.currentAngleDeg : 45f;
    public static float Power   => (Instance && Instance.powerSlider) ? Instance.powerSlider.value : 0.75f;

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (panelRoot) panelRoot.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!active) return;

        // Angle 단계: 부채꼴 위 화살표가 자동 왕복
        if (aiming)
        {
            angleT += arrowSweepSpeed * Time.deltaTime;            // 0~∞
            float ping = 0.5f * (1f + Mathf.Sin(angleT * Mathf.PI)); // 0~1
            currentAngleDeg = Mathf.Lerp(minAngleDeg, maxAngleDeg, ping);

            UpdateArrowRotation();

            if (hintText) hintText.text = "각도 조절 중… Enter로 확정";

            if (Input.GetKeyDown(KeyCode.Return))
            {
                StartPower(); // → 이때부터 파워 핑퐁 + 캐스팅 트리거
            }
        }
        // Power 단계: 슬라이더가 0.5~1.0을 자동 왕복
        else if (powering)
        {
            powerT += powerPingPongSpeed * Time.deltaTime;
            float t01 = 0.5f * (1f + Mathf.Sin(powerT * Mathf.PI));
            float p = Mathf.Lerp(minPower, maxPower, t01);
            if (powerSlider) powerSlider.value = p;

            if (hintText) hintText.text = "파워 조절 중… 발사 타이밍에 적용됨 (취소: Esc)";
        }

        // 취소
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelAll();
        }
    }

    // === 외부 진입: 각도 UI 시작(아직 캐스팅 트리거 걸지 않음; 조절 중 발사 방지) ===
    public void StartAngle(Transform firePoint, float facingSign, Animator anim, CharacterCombat combat, float seedAngle = 45f)
    {
        this.firePoint = firePoint;
        this.facingSign = Mathf.Sign(facingSign); // facingSign이 0이 되는 경우를 방지
        this.targetAnimator = anim;
        this.targetCombat = combat;
        // [추가] anim 게임오브젝트에서 CommonAttackInput 컴포넌트를 가져와 저장합니다.
        this.attackInput = anim.GetComponent<CommonAttackInput>();
        
        // 캐릭터 이동/공격 잠금
        if (targetCombat) targetCombat.SetCasting(true);

        currentAngleDeg = Mathf.Clamp(seedAngle, minAngleDeg, maxAngleDeg);
        angleT = 0f;
        powerT = 0f;

        active = true; aiming = true; powering = false;

        if (angleArc)  SetupAngleArc();
        if (powerSlider)
        {
            powerSlider.minValue = minPower;
            powerSlider.maxValue = maxPower;
            powerSlider.value = (minPower + maxPower) * 0.75f;
        }

        if (panelRoot) panelRoot.gameObject.SetActive(true);
        UpdateArrowRotation();
        if (hintText) hintText.text = "각도 조절 중… Enter로 확정";
    }

    // Angle 확정 → Power 시작(★이 시점에만 캐스팅 트리거)
    void StartPower()
    {
        aiming = false;
        powering = true;
        powerT = 0f;

        // [수정] 직접 애니메이터를 제어하는 대신, RPC를 호출합니다.
        // attackInput이 있고, 그 안에 PhotonView가 있어야 RPC 호출이 가능합니다.
        if (attackInput != null)
        {
            PhotonView pv = attackInput.GetComponent<PhotonView>();
            if (pv != null)
                pv.RPC("PlayCastingAnimationRPC", RpcTarget.All);
        }
    }

    // 발사 끝나고 값 사용 후 닫기(외부/내부에서 호출)
    public static void Close() { if (Instance) Instance.EndAll(); }

    void EndAll()
    {
        active = false;
        aiming = false;
        powering = false;

        if (panelRoot) panelRoot.gameObject.SetActive(false);

        // 캐릭터 잠금 해제
        if (targetCombat) targetCombat.SetCasting(false);

        // 레퍼런스 정리
        firePoint = null;
        targetAnimator = null;
        targetCombat = null;
        attackInput = null; // [추가] 참조 정리
    }

    void CancelAll()
    {
        // 취소 시에도 잠금 해제
        EndAll();
    }

    // --- 부채꼴/화살표 보조 ---
    void SetupAngleArc()
    {
        // angleArc는 Image(Filled, Radial360). FillOrigin=Top, FillAmount는 (max-min)/360
        // 시각 가이드는 최소/최대 범위가 색으로 보이게 해도 되고, 단순 배경이어도 무방
        // 여기서는 불변 UI로 두고, 화살표만 회전
    }

    void UpdateArrowRotation()
    {
        if (!arrow) return;
        float z = currentAngleDeg * facingSign; // 좌/우 바라보는 방향 반영
        arrow.localRotation = Quaternion.Euler(0f, 0f, z);
    }
}
