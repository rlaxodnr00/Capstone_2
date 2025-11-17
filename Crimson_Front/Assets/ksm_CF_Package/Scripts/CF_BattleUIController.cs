using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public enum BattleUIState { Main, Angle, Power, Move }

public class CF_BattleUIController : MonoBehaviour
{
    [Header("Main Panels")]
    public GameObject panelMain;
    [Header("Angle Panels")]
    public GameObject panelAngle;
    public GameObject AngleIndicator;
    [Header("Power Panels")]
    public GameObject panelPower;
    public GameObject DamageBar;
    [Header("Move Panels")]
    public GameObject panelMove;
    [Header("Turn Text")]
    public TextMeshProUGUI turnText;
    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private Color timerNormalColor = Color.black;
    [SerializeField] private Color timerWarningColor = Color.red;
    [SerializeField] private float timerWarningThreshold = 5f;
    [SerializeField] private Image timerFillImage;
    [SerializeField] private float timerFillLerpSpeed = 1f;
    [Header("Controls")]
    [SerializeField] private Button turnEndButton;
    [Header("Hazard UI")]
    [SerializeField] private TextMeshProUGUI hazardStatusText;

    private float lastTimerValue = -1f;
    private float lastTimerTotal = -1f;
    private string lastTurnOwnerText = null;
    private float targetFillAmount = 1f;
    private readonly Dictionary<string, int> activeEnvironmentEffects = new();
    private string lastTelegraphMessage;

    private void Awake()
    {
        if (timerText == null)
        {
            Transform timerTransform = transform.Find("TimerBar/Text_AP");
            if (timerTransform != null)
            {
                timerText = timerTransform.GetComponent<TextMeshProUGUI>();
            }

            if (timerText == null)
            {
                Debug.LogWarning("[CF_BattleUIController] TimerBar/Text_AP 참조를 찾을 수 없습니다. 인스펙터에서 수동으로 할당해주세요.");
            }
        }

        if (timerFillImage == null)
        {
            Transform fillTransform = transform.Find("TimerBar/Fill");
            if (fillTransform != null)
            {
                timerFillImage = fillTransform.GetComponent<Image>();
            }

            if (timerFillImage == null)
            {
                Debug.LogWarning("[CF_BattleUIController] TimerBar/Fill 이미지 참조를 찾을 수 없습니다. 인스펙터에서 수동으로 할당해주세요.");
            }
            else
            {
                targetFillAmount = timerFillImage.fillAmount;
            }
        }

        if (turnEndButton == null)
        {
            Transform buttonTransform = transform.Find("Panel_Header/Btn_TurnEnd");
            if (buttonTransform != null)
            {
                turnEndButton = buttonTransform.GetComponent<Button>();
            }

            if (turnEndButton == null)
            {
                Debug.LogWarning("[CF_BattleUIController] Panel_Header/Btn_TurnEnd 버튼 참조를 찾을 수 없습니다. 인스펙터에서 수동으로 할당해주세요.");
            }
        }
    }

    public void SetState(BattleUIState s){
        panelMain.SetActive(s==BattleUIState.Main);
        panelAngle.SetActive(s == BattleUIState.Angle);
        AngleIndicator.SetActive(s==BattleUIState.Angle);
        panelPower.SetActive(s == BattleUIState.Power);
        DamageBar.SetActive(s==BattleUIState.Power);
        panelMove.SetActive(s==BattleUIState.Move);
    }

    void Start() { SetState(BattleUIState.Main); }
    
    public void OnClickToMain()  => SetState(BattleUIState.Main);
    public void OnClickToAngle() => SetState(BattleUIState.Angle);
    public void OnClickToPower() => SetState(BattleUIState.Power);
    public void OnClickToMove()  => SetState(BattleUIState.Move);

    private void OnEnable()
    {
        if (turnEndButton != null)
        {
            turnEndButton.onClick.AddListener(HandleTurnEndButtonClicked);
        }
    }

    private void OnDisable()
    {
        if (turnEndButton != null)
        {
            turnEndButton.onClick.RemoveListener(HandleTurnEndButtonClicked);
        }
    }

    public void UpdateTurnTimer(float secondsRemaining, float totalSeconds)
    {
        if (timerText == null)
        {
            return;
        }

        secondsRemaining = Mathf.Max(0f, secondsRemaining);
        totalSeconds = Mathf.Max(0.01f, totalSeconds);

        if (timerFillImage != null)
        {
            targetFillAmount = Mathf.Clamp01(totalSeconds > 0f ? secondsRemaining / totalSeconds : 0f);
        }

        if (Mathf.Approximately(secondsRemaining, lastTimerValue) && Mathf.Approximately(totalSeconds, lastTimerTotal))
        {
            return;
        }

        lastTimerValue = secondsRemaining;
        lastTimerTotal = totalSeconds;

        int totalSecondsInt = Mathf.CeilToInt(secondsRemaining);
        int minutes = totalSecondsInt / 60;
        int seconds = totalSecondsInt % 60;

        timerText.text = $"{minutes:00}:{seconds:00}";
        timerText.color = secondsRemaining <= timerWarningThreshold ? timerWarningColor : timerNormalColor;
    }

    public void UpdateTurnOwner(string teamName, Color teamColor, string className = null)
    {
        if (turnText == null)
        {
            return;
        }

        string hexColor = ColorUtility.ToHtmlStringRGB(teamColor);
        string coloredTeam = $"<color=#{hexColor}>{teamName}</color>";
        string composed = string.IsNullOrWhiteSpace(className)
            ? coloredTeam
            : $"{coloredTeam} : {className}";

        if (lastTurnOwnerText == composed)
        {
            return;
        }

        lastTurnOwnerText = composed;
        turnText.text = composed;
    }

    public void UpdateEnvironmentEffect(string eventId, int remainingTurns)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return;
        }

        activeEnvironmentEffects[eventId] = Mathf.Max(0, remainingTurns);
        RefreshHazardStatus();
    }

    public void ClearEnvironmentEffect(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return;
        }

        if (activeEnvironmentEffects.Remove(eventId))
        {
            RefreshHazardStatus();
        }
    }

    public void NotifyHazardTelegraph(HazardEventRuntimeInfo info)
    {
        if (info.eventId == null)
        {
            return;
        }

        lastTelegraphMessage = $"{info.eventId} : {Mathf.Max(0, info.remainingTurns)}T";
        RefreshHazardStatus();
    }

    private void RefreshHazardStatus()
    {
        if (hazardStatusText == null)
        {
            return;
        }

        if (activeEnvironmentEffects.Count == 0 && string.IsNullOrEmpty(lastTelegraphMessage))
        {
            hazardStatusText.text = "환경 효과 없음";
            return;
        }

        var lines = new List<string>();
        foreach (var kvp in activeEnvironmentEffects)
        {
            lines.Add($"{kvp.Key} - {Mathf.Max(0, kvp.Value)}T");
        }

        if (!string.IsNullOrEmpty(lastTelegraphMessage))
        {
            lines.Add(lastTelegraphMessage);
        }

        hazardStatusText.text = string.Join("\n", lines);
    }

    private void Update()
    {
        // timerFillImage가 할당되었는지 확인
        if (timerFillImage == null)
        {
            return;
        }

        // 현재 Fill 값과 목표 Fill 값이 거의 다르지 않으면 (최적화)
        if (Mathf.Approximately(timerFillImage.fillAmount, targetFillAmount))
        {
            // (선택 사항) 정확히 일치시키려면: timerFillImage.fillAmount = targetFillAmount;
            return;
        }
        timerFillImage.fillAmount = Mathf.Lerp(
            timerFillImage.fillAmount,      // 현재 값 (시작)
            targetFillAmount,             // 목표 값 (끝)
            Time.deltaTime * timerFillLerpSpeed // 보간 속도
        );
    }

    private void HandleTurnEndButtonClicked()
    {
        TurnManager turnManager = TurnManager.Instance;

        if (turnManager == null)
        {
            Debug.LogWarning("[CF_BattleUIController] TurnManager 인스턴스를 찾을 수 없어 턴 종료 요청을 수행할 수 없습니다.");
            return;
        }

        if (!turnManager.IsLocalPlayersTurn())
        {
            Debug.LogWarning("[CF_BattleUIController] 현재는 내 턴이 아니므로 턴 종료를 요청할 수 없습니다.");
            return;
        }

        turnManager.RequestEndTurn();
    }
}
