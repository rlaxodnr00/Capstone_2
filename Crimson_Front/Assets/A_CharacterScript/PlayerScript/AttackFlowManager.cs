using UnityEngine;
using UnityEngine.Events;
using Photon.Pun;

public class AttackFlowManager : MonoBehaviour
{
    public static AttackFlowManager Instance { get; private set; }

    [Header("UI 참조")]
    public FollowWorldTargetUI_Overlay angleUI;
    public AngleGaugeAuto angleGauge;
    public FollowWorldTargetUI_Overlay powerUI;
    public CFPowerUI powerGauge;

    [Header("상태")]
    private bool isFlowActive = false;
    private bool isRangedAttack = false;
    private ICharacterSkill currentSkillController;
    private Animator currentTargetAnimator; // [추가] 현재 타겟의 애니메이터 참조
    private PhotonView currentTargetPhotonView; // [수정] PhotonView를 직접 참조

    // 콜백
    private UnityAction<float, float> onFlowComplete;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        HideAllUI();
    }

    private void Update()
    {
        if (!isFlowActive) return;

        // 각도 조절 단계
        if (angleUI.gameObject.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                // 각도 확정 -> 파워 조절 단계로 전환
                float lockedAngle = angleGauge.GetCurrentAngleDeg();
                angleGauge.Pause();
                angleUI.gameObject.SetActive(false);

                ShowPowerUI();
            }
        }
        // 파워 조절 단계
        else if (powerUI.gameObject.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                // 파워 확정 -> 공격 실행
                float lockedPower = powerGauge.SampleMultiplier();
                float finalAngle = isRangedAttack ? angleGauge.GetCurrentAngleDeg() : 0f; // 근접 공격 시 각도는 0

                // [수정] 공격 확정 시점에 RPC를 통해 모든 클라이언트에서 Casting 애니메이션을 실행합니다.
                if (currentTargetPhotonView != null)
                {
                    // CharacterController2D에 추가될 RPC 함수를 호출합니다.
                    currentTargetPhotonView.RPC("PlayCastingAnimationRPC", RpcTarget.All); 
                }

                onFlowComplete?.Invoke(finalAngle, lockedPower);
                EndFlow();
            }
        }

        // 취소
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            EndFlow();
        }
    }

    /// <summary>
    /// 공격 흐름을 시작합니다.
    /// </summary>
    /// <param name="skillController">현재 스킬을 사용하는 캐릭터의 스킬 컨트롤러</param>
    /// <param name="target">UI가 따라다닐 대상 캐릭터</param>
    /// <param name="isRanged">원거리 공격 여부</param>
    /// <param name="onComplete">완료 시 호출될 콜백 (angle, power)</param>
    public void StartFlow(ICharacterSkill skillController, Transform target, bool isRanged, UnityAction<float, float> onComplete)
    {
        if (isFlowActive) return;

        isFlowActive = true;
        currentSkillController = skillController;
        isRangedAttack = isRanged;
        onFlowComplete = onComplete;
        // [수정] 애니메이터 대신 PhotonView를 저장합니다.
        currentTargetPhotonView = target.GetComponent<PhotonView>();

        if (isRanged)
        {
            ShowAngleUI();
        }
        else
        {
            ShowPowerUI();
        }
    }

    private void ShowAngleUI()
    {
        angleUI.target = currentTargetPhotonView.transform;
        angleUI.gameObject.SetActive(true);
        angleGauge.Play();
    }

    private void ShowPowerUI()
    {
        powerUI.target = currentTargetPhotonView.transform;
        powerUI.gameObject.SetActive(true);
    }

    private void EndFlow()
    {
        isFlowActive = false;
        HideAllUI();
        onFlowComplete = null;
        currentSkillController = null;
        currentTargetPhotonView = null; // [수정] 참조 정리
    }

    private void HideAllUI()
    {
        if (angleUI) angleUI.gameObject.SetActive(false);
        if (powerUI) powerUI.gameObject.SetActive(false);
    }
}
