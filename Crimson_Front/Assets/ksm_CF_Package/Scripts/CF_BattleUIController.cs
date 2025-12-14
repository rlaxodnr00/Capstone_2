using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections;
using Photon.Pun;
using Photon.Realtime;

public enum BattleUIState { Main, Angle, Power, Move }

public class CF_BattleUIController : MonoBehaviourPunCallbacks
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
    [Header("Turn Order UI (New)")] // 행동 서열 UI
    [SerializeField] private TurnSlotUI currentTurnSlot; // 가장 큰 슬롯 (현재 턴)
    [SerializeField] private List<TurnSlotUI> nextTurnSlots; // 대기열 슬롯들 (작은 것들)
    [SerializeField] private List<EventIconDef> eventIcons; // 인스펙터에서 설정할 이벤트 아이콘들
    [SerializeField] private Color teamBlueColor = Color.blue;
    [SerializeField] private Color teamRedColor = Color.red;
    [Header("Round Bar UI")] // 라운드 바 (최상단 고정)
    [SerializeField] private TurnMarkerUI roundBar; // 최상단에 고정된 라운드 바
    [Header("Timer")]
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private Color timerNormalColor = Color.black;
    [SerializeField] private Color timerWarningColor = Color.red;
    [SerializeField] private float timerWarningThreshold = 5f;
    [SerializeField] private Image timerFillImage;
    [SerializeField] private float timerFillLerpSpeed = 1f;
    [Header("Controls")]
    [SerializeField] private Button turnEndButton;
    private bool turnEndButtonCooldown = false;
    private float turnEndButtonCooldownDuration = 2.0f;
    [Header("Hazard UI")]

    [Header("Camera Controls")]
    [SerializeField] private Button overviewToggleButton; // CharacterChangeButton 용도 변경: 카메라 전경 토글

    [Header("Action Buttons")]
    public Button attackButton;     // 기본 공격 버튼
    public Button[] skillButton;      // 스킬 버튼

    [SerializeField] private TextMeshProUGUI hazardStatusText;

    [Header("Game End UI")]
    [SerializeField] private GameObject gameEndPanel;
    [SerializeField] private TextMeshProUGUI resultText;
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private GameObject inputBlocker;

    private float lastTimerValue = -1f;
    private float lastTimerTotal = -1f;
    private string lastTurnOwnerText = null;
    private float targetFillAmount = 1f;
    private bool isGameEnded = false;
    private bool shouldLoadMainMenu = false;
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

        if (overviewToggleButton == null)
        {
            Transform buttonTransform = panelMain != null
                ? panelMain.transform.Find("CharacterChangeButton")
                : transform.Find("Panel_Main/CharacterChangeButton");
            if (buttonTransform != null)
            {
                overviewToggleButton = buttonTransform.GetComponent<Button>();
            }

            if (overviewToggleButton == null)
            {
                Debug.LogWarning("[CF_BattleUIController] CharacterChangeButton(?? ?? ??) ??? ?? ? ????. ?????? ?? ????? ??? ??????.");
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

    void Start()
    {
        SetState(BattleUIState.Main);

        // 게임 종료 UI 초기화
        if (gameEndPanel != null)
        {
            gameEndPanel.SetActive(false);
        }
        if (countdownText != null)
        {
            countdownText.text = "";
        }
        if (resultText != null)
        {
            resultText.text = "";
        }
    }
    
    public void OnClickToMain()  => SetState(BattleUIState.Main);
    public void OnClickToAngle() => SetState(BattleUIState.Angle);
    public void OnClickToPower() => SetState(BattleUIState.Power);
    public void OnClickToMove()  => SetState(BattleUIState.Move);

    private void OnEnable()
    {
        // TurnManager 이벤트 구독
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnGameEnded += HandleGameEnd;
            TurnManager.Instance.OnTurnPreviewUpdated += UpdateTurnListUI;
            TurnManager.Instance.OnTurnEnded += HandleTurnEnded;
            TurnManager.Instance.OnTurnStarted += OnTurnStartedInternal;
        }
        else
        {
            Debug.LogWarning("[CF_BattleUIController] TurnManager 인스턴스를 찾을 수 없습니다. 코루틴으로 대기합니다.");
            // TurnManager가 아직 생성되지 않았을 경우 코루틴으로 대기
            StartCoroutine(Co_SubscribeToTurnManager());
        }

        if (turnEndButton != null) turnEndButton.onClick.AddListener(HandleTurnEndButtonClicked);
        if (overviewToggleButton != null) overviewToggleButton.onClick.AddListener(HandleOverviewButtonClicked);
    }

    private void OnDisable()
    {
        // TurnManager 이벤트 구독 해제
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnGameEnded -= HandleGameEnd;

            // 구독 해제
            TurnManager.Instance.OnTurnPreviewUpdated -= UpdateTurnListUI;
            TurnManager.Instance.OnTurnEnded -= HandleTurnEnded;
            TurnManager.Instance.OnTurnStarted -= OnTurnStartedInternal;
        }

        if (turnEndButton != null) turnEndButton.onClick.RemoveListener(HandleTurnEndButtonClicked);
        if (overviewToggleButton != null) overviewToggleButton.onClick.RemoveListener(HandleOverviewButtonClicked);
    }

    public void SetPlayerActionButtonsActive(bool active)
    {
        if (attackButton != null)
        {
            attackButton.interactable = active;
        }

        if (skillButton != null)
        {
            // [요청사항] 여러 개의 스킬 버튼을 모두 처리하도록 수정
            foreach (var btn in skillButton)
            {
                if (btn != null) {
                    btn.interactable = active;
                }
            }
        }

        if (turnEndButton != null)
        {
            // 쿨타임 중이 아닐 때만 활성화 상태 변경
            if (!turnEndButtonCooldown)
            {
                turnEndButton.interactable = active;
            }
        }
    }
    
    /// <summary>
    /// 턴이 시작될 때 호출되어 턴 종료 버튼 상태를 업데이트합니다.
    /// </summary>
    private void OnTurnStartedInternal(GameObject character)
    {
        UpdateTurnEndButtonState();
    }

    // 턴 리스트(행동 서열) UI 갱신 로직
    private void UpdateTurnListUI(List<TurnPreviewData> previewList)
    {
        if (previewList == null || previewList.Count == 0)
        {
            // 리스트가 비어있으면 모든 슬롯 비우기
            if (currentTurnSlot != null) currentTurnSlot.Clear();
            for (int i = 0; i < nextTurnSlots.Count; i++)
            {
                if (nextTurnSlots[i] != null) nextTurnSlots[i].Clear();
            }
            return;
        }

        // 1. 현재 턴 (가장 큰 슬롯)
        if (previewList.Count > 0)
        {
            UpdateSingleSlot(currentTurnSlot, previewList[0]);
        }
        else
        {
            if (currentTurnSlot != null) currentTurnSlot.Clear();
        }

        // 2. 대기열 (작은 슬롯들) - 라운드 마커는 제외하고 캐릭터와 이벤트만 표시
        // 사망한 캐릭터는 이미 GetTurnPreview에서 필터링되었으므로, 
        // 여기서는 previewList의 항목들을 순서대로 슬롯에 배치하면 됨
        // 항상 5개의 슬롯을 표시하도록 보장 (살아있는 캐릭터가 부족하면 빈 슬롯으로 채움)
        int slotIndex = 0;
        int previewIndex = 1; // previewList[0]은 현재 턴이므로 1부터 시작
        
        // 대기열 슬롯을 모두 채울 때까지 반복 (항상 5개 슬롯 유지)
        while (slotIndex < nextTurnSlots.Count)
        {
            // previewList에 더 이상 항목이 없으면 빈 슬롯으로 채움
            if (previewIndex >= previewList.Count)
            {
                if (nextTurnSlots[slotIndex] != null)
                {
                    nextTurnSlots[slotIndex].Clear();
                }
                slotIndex++;
                continue;
            }

            // 라운드 마커는 슬롯에 표시하지 않음 (고정 라운드 바에서 처리)
            if (previewList[previewIndex].Type == TurnPreviewData.SlotType.RoundMarker)
            {
                previewIndex++;
                continue;
            }

            // 사망한 캐릭터는 이미 GetTurnPreview에서 필터링되었지만, 
            // 혹시 모를 상황을 대비해 한 번 더 체크
            if (previewList[previewIndex].Type == TurnPreviewData.SlotType.Character)
            {
                PhotonView view = PhotonView.Find(previewList[previewIndex].ViewID);
                if (view == null)
                {
                    // 사망한 캐릭터는 건너뛰고 다음 항목으로
                    previewIndex++;
                    continue;
                }
            }

            // 유효한 항목을 슬롯에 배치
            UpdateSingleSlot(nextTurnSlots[slotIndex], previewList[previewIndex]);
            slotIndex++;
            previewIndex++;
        }

        // 3. 라운드 바 업데이트 (현재 캐릭터 기준으로 다음 턴까지의 행동 값)
        UpdateRoundBar(previewList);
    }

    // 단일 슬롯 업데이트
    private void UpdateSingleSlot(TurnSlotUI slot, TurnPreviewData data)
    {
        if (slot == null) return;

        switch (data.Type)
        {
            case TurnPreviewData.SlotType.Character:
                // 사망한 캐릭터는 슬롯 비우기
                PhotonView view = PhotonView.Find(data.ViewID);
                if (view == null)
                {
                    slot.Clear();
                    return;
                }
                Color teamColor = GetTeamColor(data.ViewID);
                slot.SetCharacter(data.ViewID, data.ActionValue, teamColor);
                break;

            // RoundMarker는 더 이상 슬롯에 표시하지 않음 (고정 라운드 바에서 처리)
            // case TurnPreviewData.SlotType.RoundMarker:
            //     int roundNumber = data.ViewID;
            //     slot.SetRoundMarker(roundNumber, data.ActionValue);  
            //     break;

            case TurnPreviewData.SlotType.BattleEvent:
                Sprite icon = GetEventIconSprite(data.EventID);
                slot.SetEvent(data.EventID, data.ActionValue, icon);
                break;
        }
    }

    private Color GetTeamColor(int viewID)
    {
        // TeamManager 찾기 (싱글톤이 아니므로 FindFirstObjectByType 사용)
        TeamManager teamManager = FindFirstObjectByType<TeamManager>();
        if (teamManager == null) return Color.white;

        PhotonView view = PhotonView.Find(viewID);
        if (view == null) return Color.white;

        // TeamManager의 PlayerTeams 딕셔너리에서 팀 정보 가져오기
        if (teamManager.PlayerTeams.TryGetValue(view.OwnerActorNr, out var side))
        {
            return side == TeamManager.TeamSide.Blue ? teamBlueColor : teamRedColor;
        }

        return Color.white;
    }

    private Sprite GetEventIconSprite(string eventID)
    {
        // 인스펙터에 등록된 아이콘 리스트에서 검색
        if (eventIcons == null || eventIcons.Count == 0 || string.IsNullOrEmpty(eventID))
        {
            return null;
        }
        
        var def = eventIcons.Find(x => x != null && x.eventID == eventID);
        if (def == null)
        {
            // 이벤트 ID에 해당하는 아이콘을 찾지 못한 경우
            Debug.LogWarning($"[CF_BattleUIController] 이벤트 아이콘을 찾을 수 없습니다: eventID={eventID}");
            return null;
        }
        
        return def.icon;
    }

    /// <summary>
    /// 라운드 바를 업데이트합니다. TurnManager에서 제공하는 라운드 정보를 직접 사용합니다.
    /// </summary>
    private void UpdateRoundBar(List<TurnPreviewData> previewList)
    {
        if (roundBar == null) return;
        if (TurnManager.Instance == null) return;

        // [수정] TurnManager에서 직접 라운드 정보 가져오기 (동기화된 값 사용)
        var roundInfo = GetRoundInfoFromTurnManager();
        
        if (roundInfo.HasValue)
        {
            int currentRound = roundInfo.Value.currentRound;
            float actionValueToNextRound = roundInfo.Value.actionValueToNextRound;
            
            // 라운드 바 업데이트 (다음 라운드까지의 행동 값 표시)
            // 게임 종료 조건: 20라운드 도달 시 (20라운드가 시작되면 종료)
            // 따라서 currentRound가 20 이상이면 게임 종료 상태
            if (currentRound < 20 && actionValueToNextRound >= 0)
            {
                roundBar.Activate(currentRound, actionValueToNextRound);
            }
            else if (currentRound >= 20)
            {
                // 20라운드 도달 시에도 표시 (게임 종료 상태)
                roundBar.Activate(20, 0f);
            }
            else
            {
                // 행동 값이 0 미만이면 비활성화
                roundBar.Deactivate();
            }
        }
        else
        {
            // 라운드 정보가 없으면 비활성화
            roundBar.Deactivate();
        }
    }

    /// <summary>
    /// TurnManager를 통해 라운드 정보를 가져옵니다.
    /// </summary>
    private (int currentRound, float actionValueToNextRound)? GetRoundInfoFromTurnManager()
    {
        if (TurnManager.Instance == null) return null;
        return TurnManager.Instance.GetRoundInfo();
    }


    private void OnDestroy()
    {
        // TurnManager 이벤트 구독 해제
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnGameEnded -= HandleGameEnd;
        }
    }

    private IEnumerator Co_SubscribeToTurnManager()
    {
    // TurnManager.Instance가 생성될 때까지 대기
    while (TurnManager.Instance == null)
    {
        yield return null; 
    }

    // 중복 구독 방지를 위해 뺐다가 다시 연결
    TurnManager.Instance.OnGameEnded -= HandleGameEnd;
    TurnManager.Instance.OnGameEnded += HandleGameEnd;

    // [추가됨] 행동 서열 UI 이벤트 구독
    TurnManager.Instance.OnTurnPreviewUpdated -= UpdateTurnListUI;
    TurnManager.Instance.OnTurnPreviewUpdated += UpdateTurnListUI;
    TurnManager.Instance.OnTurnEnded -= HandleTurnEnded;
    TurnManager.Instance.OnTurnEnded += HandleTurnEnded;
    TurnManager.Instance.OnTurnStarted -= OnTurnStartedInternal;
    TurnManager.Instance.OnTurnStarted += OnTurnStartedInternal;

    Debug.Log("[CF_BattleUIController] TurnManager 이벤트 구독 완료!");
    }

    public void UpdateTurnTimer(float secondsRemaining, float totalSeconds)
    {
        if (timerText == null) return;

        secondsRemaining = Mathf.Max(0f, secondsRemaining);
        totalSeconds = Mathf.Max(0.01f, totalSeconds);

        if (timerFillImage != null)
        {
            float newFillAmount = Mathf.Clamp01(totalSeconds > 0f ? secondsRemaining / totalSeconds : 0f);
            if (newFillAmount >= 0.99f || newFillAmount > timerFillImage.fillAmount + 0.1f)
            {
                timerFillImage.fillAmount = newFillAmount; // 즉시 적용 (Snap)
            }

            targetFillAmount = newFillAmount;
        }

        if (Mathf.Approximately(secondsRemaining, lastTimerValue) && Mathf.Approximately(totalSeconds, lastTimerTotal))
        {
            return;
        }

        lastTimerValue = secondsRemaining;
        lastTimerTotal = totalSeconds;

        int totalSecondsInt = Mathf.CeilToInt(secondsRemaining);

        timerText.text = $"{totalSecondsInt / 60:00}:{totalSecondsInt % 60:00}";
        timerText.color = secondsRemaining <= timerWarningThreshold ? timerWarningColor : timerNormalColor;
    }

    public void UpdateTurnOwner(string teamName, Color teamColor, string className = null)
    {
        if (turnText == null) return;

        string hexColor = ColorUtility.ToHtmlStringRGB(teamColor);
        string text = string.IsNullOrWhiteSpace(className) 
            ? $"<color=#{hexColor}>{teamName}</color>" 
            : $"<color=#{hexColor}>{teamName}</color> : {className}";

        if (lastTurnOwnerText != text)
        {
            lastTurnOwnerText = text;
            turnText.text = text;
        }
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
        // 게임 종료 시 UI 업데이트 중단
        if (isGameEnded)
        {
            return;
        }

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
        // 게임 종료 시 턴 종료 버튼 비활성화
        if (isGameEnded)
        {
            return;
        }

        // 쿨타임 체크 (중복 클릭 방지)
        if (turnEndButtonCooldown)
        {
            return;
        }

        TurnManager turnManager = TurnManager.Instance;

        if (turnManager == null)
        {
            Debug.LogWarning("[CF_BattleUIController] TurnManager 인스턴스를 찾을 수 없어 턴 종료 요청을 수행할 수 없습니다.");
            return;
        }

        if (turnManager.IsGameEnded())
        {
            return;
        }

        if (!turnManager.IsLocalPlayersTurn())
        {
            Debug.LogWarning("[CF_BattleUIController] 현재는 내 턴이 아니므로 턴 종료를 요청할 수 없습니다.");
            return;
        }

        // 쿨타임 시작
        StartCoroutine(TurnEndButtonCooldownCoroutine());

        turnManager.RequestEndTurn();
    }

    /// <summary>
    /// 턴 종료 버튼의 쿨타임을 관리하는 코루틴입니다.
    /// </summary>
    private IEnumerator TurnEndButtonCooldownCoroutine()
    {
        turnEndButtonCooldown = true;
        
        // 버튼 비활성화
        if (turnEndButton != null)
        {
            turnEndButton.interactable = false;
        }

        yield return new WaitForSeconds(turnEndButtonCooldownDuration);

        turnEndButtonCooldown = false;

        // 쿨타임 종료 후 버튼 상태 업데이트 (현재 턴 상태에 맞게)
        UpdateTurnEndButtonState();
    }

    private void HandleOverviewButtonClicked()
    {
        var manager = BattleManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[CF_BattleUIController] BattleManager 인스턴스를 찾을 수 없어 전경 시점을 토글하지 못했습니다.");
            return;
        }

        manager.ToggleCameraOverview();
    }

    private void HandleTurnEnded(GameObject endedCharacter)
    {
        if (isGameEnded) return;
        SetState(BattleUIState.Main);
        
        // 턴 종료 시 버튼 상태 업데이트
        UpdateTurnEndButtonState();
    }
    
    /// <summary>
    /// 턴 종료 버튼의 상태를 현재 턴 정보에 맞게 업데이트합니다.
    /// </summary>
    private void UpdateTurnEndButtonState()
    {
        if (turnEndButton == null || isGameEnded) return;
        
        TurnManager turnManager = TurnManager.Instance;
        if (turnManager == null) return;
        
        // 쿨타임 중이 아닐 때만 상태 변경
        if (!turnEndButtonCooldown)
        {
            bool shouldBeActive = !turnManager.IsGameEnded() && turnManager.IsLocalPlayersTurn();
            turnEndButton.interactable = shouldBeActive;
        }
    }

    #region 게임 종료 처리

    /// <summary>
    /// 게임 종료 이벤트를 처리하고 연출을 시작합니다.
    /// </summary>
    private void HandleGameEnd(TurnManager.GameResult result)
    {
        if (isGameEnded) return;
        isGameEnded = true;

        Debug.Log($"[CF_BattleUIController] 게임 종료 - 결과: {result}");

        // 플레이어 입력 막기
        if (inputBlocker != null)
        {
            inputBlocker.SetActive(true);
        }

        // 결과 텍스트 설정
        string resultString = result switch
        {
            TurnManager.GameResult.Win => "Win",
            TurnManager.GameResult.Lose => "Lose",
            TurnManager.GameResult.Draw => "Draw",
            _ => "Unknown"
        };

        if (resultText != null)
        {
            resultText.text = resultString;
        }

        // 게임 종료 패널 표시
        if (gameEndPanel != null)
        {
            gameEndPanel.SetActive(true);
        }

        // 카운트다운 시작
        StartCoroutine(CountdownCoroutine());
    }

    /// <summary>
    /// 10초 카운트다운을 진행하고 0초가 되면 메인 화면으로 이동합니다.
    /// </summary>
    private IEnumerator CountdownCoroutine()
    {
        int countdown = 10;

        while (countdown > 0)
        {
            if (countdownText != null)
            {
                countdownText.text = countdown.ToString();
            }

            yield return new WaitForSecondsRealtime(1f);
            countdown--;
        }

        // 0초 표시
        if (countdownText != null)
        {
            countdownText.text = "0";
        }

        yield return new WaitForSeconds(0.5f);

        // 메인 화면으로 이동
        LoadMainMenu();
    }

    /// <summary>
    /// 메인 화면으로 이동합니다.
    /// </summary>
    private void LoadMainMenu()
    {
        Debug.Log("[CF_BattleUIController] 메인 화면으로 이동합니다.");

        // Photon 룸에서 나가기
        if (PhotonNetwork.InRoom)
        {
            shouldLoadMainMenu = true;
            PhotonNetwork.LeaveRoom();
            
            // OnLeftRoom이 호출되지 않을 경우를 대비해 타임아웃 설정
            StartCoroutine(LoadMainMenuTimeout());
        }
        else
        {
            // 이미 룸에 없으면 바로 씬 전환
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    /// <summary>
    /// OnLeftRoom이 호출되지 않을 경우를 대비한 타임아웃 코루틴
    /// </summary>
    private IEnumerator LoadMainMenuTimeout()
    {
        yield return new WaitForSeconds(2f);
        
        if (shouldLoadMainMenu)
        {
            Debug.LogWarning("[CF_BattleUIController] OnLeftRoom 타임아웃 - 강제로 메인 메뉴로 이동합니다.");
            shouldLoadMainMenu = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    #region Photon Callbacks

    /// <summary>
    /// 룸을 나간 후 호출되는 콜백입니다.
    /// 여기서 메인 메뉴로 씬을 전환합니다.
    /// </summary>
    public override void OnLeftRoom()
    {
        Debug.Log("[CF_BattleUIController] OnLeftRoom 콜백 - 메인 메뉴로 전환합니다.");

        if (shouldLoadMainMenu)
        {
            shouldLoadMainMenu = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    /// <summary>
    /// 다른 플레이어가 방을 나갔을 때 호출됩니다.
    /// 마스터가 먼저 나가면 클라이언트도 게임 종료 처리를 합니다.
    /// </summary>
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"[CF_BattleUIController] 플레이어 퇴장: Actor#{otherPlayer.ActorNumber}");

        // 게임이 종료되지 않았고, 다른 플레이어가 나갔다면 게임 종료 처리
        if (!isGameEnded)
        {
            Debug.Log("[CF_BattleUIController] 다른 플레이어가 나가서 게임을 종료합니다.");
            Debug.Log("상대방의 이탈로 인한 부전승 처리");
            HandleGameEnd(TurnManager.GameResult.Win);
        }
    }

    /// <summary>
    /// 연결이 끊어졌을 때 호출됩니다.
    /// </summary>
    public override void OnDisconnected(DisconnectCause cause)
    {
        Debug.LogWarning($"[CF_BattleUIController] 연결 끊김: {cause}");

        // 연결이 끊어졌을 때도 메인 메뉴로 이동
        if (shouldLoadMainMenu)
        {
            shouldLoadMainMenu = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }

    #endregion

    #endregion
}

