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
    [SerializeField] private CF_BattleUIController battleUIController;

    [Header("상태")]
    private bool isFlowActive = false;
    private bool isRangedAttack = false;
    private ICharacterSkill currentSkillController;
    private Animator currentTargetAnimator; // [추가] 현재 타겟의 애니메이션 참조
    private PhotonView currentTargetPhotonView; // [수정] PhotonView를 직접 참조

    private Coroutine endFlowRoutine; // Coroutine that ends the flow after showing the result
    // 콜백
    private UnityAction<float, float> onFlowComplete;
    
    // [추가] 미니게임 진행 중 AP 체크용
    private CharacterAP currentCharacterAP;
    private int requiredAP = 0;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        HideAllUI();

        if (battleUIController == null)
        {
            battleUIController = FindFirstObjectByType<CF_BattleUIController>();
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

    private void Update()
    {
        if (!isFlowActive) return;

        if (ShouldCancelFlow())
        {
            EndFlow();
            return;
        }

        // [추가] 미니게임 진행 중 AP가 부족해졌는지 체크
        if (currentCharacterAP != null && requiredAP > 0)
        {
            if (!currentCharacterAP.HasEnoughAP(requiredAP))
            {
                // AP가 부족하면 미니게임을 취소하고 초기 상태로 돌아감
                Debug.LogWarning($"[AttackFlowManager] 미니게임 진행 중 AP가 부족하여 공격을 취소합니다. (필요: {requiredAP}, 현재: {currentCharacterAP.CurrentAP})");
                EndFlow();
                return;
            }
        }
    }

    private bool ShouldCancelFlow()
    {
        bool selecting =
            (angleUI != null && angleUI.gameObject.activeSelf) ||
            (powerUI != null && powerUI.gameObject.activeSelf);
        if (!selecting) return false;
        if (TurnManager.Instance == null) return false;
        if (!TurnManager.Instance.IsLocalPlayersTurn()) return true;
        if (currentTargetPhotonView != null && !TurnManager.Instance.IsCurrentTurn(currentTargetPhotonView)) return true;
        return false;
    }

    /// <summary>
    /// 공격 흐름을 시작합니다.
    /// </summary>
    /// <param name="skillController">현재 스킬을 사용할 캐릭터의 스킬 컨트롤러</param>
    /// <param name="target">UI가 따라다닐 대상 캐릭터</param>
    /// <param name="isRanged">원거리 공격 여부</param>
    /// <param name="onComplete">완료 시 호출할 콜백 (angle, power)</param>
    /// <param name="characterAP">캐릭터의 AP 컴포넌트 (미니게임 중 AP 체크용)</param>
    /// <param name="apCost">필요한 AP 비용 (미니게임 중 AP 체크용)</param>
    public void StartFlow(ICharacterSkill skillController, Transform target, bool isRanged, UnityAction<float, float> onComplete, CharacterAP characterAP = null, int apCost = 0)
    {
        if (isFlowActive) return;

        if (TurnManager.Instance != null)
        {
            if (!TurnManager.Instance.IsLocalPlayersTurn()) return;

            var targetPv = target != null ? target.GetComponent<PhotonView>() : null;
            if (targetPv != null && !TurnManager.Instance.IsCurrentTurn(targetPv))
            {
                return;
            }
        }

        if (endFlowRoutine != null)
        {
            StopCoroutine(endFlowRoutine);
            endFlowRoutine = null;
        }

        isFlowActive = true;
        currentSkillController = skillController;
        isRangedAttack = isRanged;
        onFlowComplete = onComplete;
        // [수정] 애니메이터는 필요 시 확장. PhotonView를 직접 기록.
        currentTargetPhotonView = target.GetComponent<PhotonView>();
        // [추가] 미니게임 진행 중 AP 체크를 위한 정보 저장
        currentCharacterAP = characterAP;
        requiredAP = apCost;
        if (powerGauge != null)
        {
            powerGauge.SetTarget(target);
        }

        if (isRanged)
        {
            ShowAngleUI();
        }
        else
        {
            ShowPowerUI();
        }
    }

    /// <summary>
    /// [추가] UI의 "선택" 버튼에 연결할 메서드입니다.
    /// </summary>
    public void OnConfirmButton()
    {
        if (!isFlowActive) return;

        // 각도 조절 단계에서 확정
        if (angleUI.gameObject.activeSelf)
        {
            angleGauge.Pause();
            angleUI.gameObject.SetActive(false);
            ShowPowerUI();
        }
        // 파워 조절 단계에서 확정
        else if (powerUI.gameObject.activeSelf)
        {
            // 파워 확정 -> 공격 실행
            var judgment = powerGauge != null
                ? powerGauge.SampleJudgment()
                : new CFPowerUI.JudgmentResult { multiplier = 1f, label = "Default", color = Color.white };
            float lockedPower = Mathf.Max(0.01f, judgment.multiplier);
            float finalAngle = isRangedAttack ? angleGauge.GetCurrentAngleDeg() : 0f;

            // 모든 클라이언트에서 Casting 애니메이션 실행
            if (currentTargetPhotonView != null)
            {
                currentTargetPhotonView.RPC("PlayCastingAnimationRPC", RpcTarget.All);
            }

            if (powerGauge != null)
            {
                powerGauge.ShowResult(judgment);
            }

            onFlowComplete?.Invoke(finalAngle, lockedPower);

            if (powerGauge != null)
            {
                powerGauge.HideBarVisuals();
            }

            // 입력 비활성화 및 결과 표시 후 UI 정리
            isFlowActive = false;
            if (endFlowRoutine != null) StopCoroutine(endFlowRoutine);
            endFlowRoutine = StartCoroutine(Co_EndFlowAfterResult(powerGauge != null ? powerGauge.resultDisplaySeconds : 0.5f));
        }
    }

    /// <summary>
    /// [추가] UI의 "취소" 버튼에 연결할 메서드입니다.
    /// </summary>
    public void OnCancelButton()
    {
        if (!isFlowActive) return;

        Debug.Log("공격 흐름이 취소되었습니다.");
        EndFlow();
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
        if (powerGauge != null)
        {
            powerGauge.ShowBarVisuals();
            powerGauge.RefreshSegments();
            powerGauge.HideResultImmediate();
        }
    }

    private void HandleTurnEnded(GameObject endedCharacter)
    {
        if (!isFlowActive) return;

        bool selecting =
            (angleUI != null && angleUI.gameObject.activeSelf) ||
            (powerUI != null && powerUI.gameObject.activeSelf);
        if (!selecting) return;

        if (endedCharacter == null || currentTargetPhotonView == null)
        {
            EndFlow();
            return;
        }

        var endedView = endedCharacter.GetComponent<PhotonView>();
        if (endedView != null && endedView.ViewID == currentTargetPhotonView.ViewID)
        {
            EndFlow();
        }
    }

    private void EndFlow()
    {
        isFlowActive = false;

        if (endFlowRoutine != null)
        {
            StopCoroutine(endFlowRoutine);
            endFlowRoutine = null;
        }

        HideAllUI();
        onFlowComplete = null;

        currentSkillController = null;
        currentTargetPhotonView = null; // [수정] 참조 정리
        // [추가] AP 체크 관련 정보 초기화
        currentCharacterAP = null;
        requiredAP = 0;

        if (battleUIController == null)
        {
            battleUIController = FindFirstObjectByType<CF_BattleUIController>();
        }
        if (battleUIController != null)
        {
            battleUIController.SetState(BattleUIState.Main);
        }
    }

    private void HideAllUI()
    {
        if (angleUI) angleUI.gameObject.SetActive(false);

        // 파워 UI는 비활성화하지 않고, 바만 숨겨 텍스트는 유지
        if (powerGauge != null)
        {
            powerGauge.HideBarVisuals();
        }
    }

    private System.Collections.IEnumerator Co_EndFlowAfterResult(float delay)
    {
        float wait = Mathf.Max(0.01f, delay);
        yield return new WaitForSecondsRealtime(wait);
        EndFlow();
    }
}
