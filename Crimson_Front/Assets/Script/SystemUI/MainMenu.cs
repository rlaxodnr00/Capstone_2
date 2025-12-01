using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;
using Photon.Realtime;
using System.Collections; // IEnumerator 사용을 위해 필수

public class MainMenu : MonoBehaviour
{
    private GameSystemManager gameSystemManager;

    [Header("Main Buttons")]
    public Button startButton;
    public Button guideButton;
    public Button optionButton;
    public Button quitButton;

    [Header("Button Style Settings")]
    public TextMeshProUGUI startButtonText;
    public Image startButtonImage;

    public Color startColor = Color.green;
    public Color cancelColor = Color.red;
    public string startString = "Start";
    public string cancelString = "Cancel";

    [Header("UI Interaction Settings")]
    public float buttonCooldownTime = 1.5f; // 버튼 쿨타임 (초) - 넉넉하게 1.5초 추천
    private bool isButtonCooldown = false;  // 현재 쿨타임 중인지 체크

    [Header("Guide Screens")]
    public CanvasGroup guideScreens;
    public CanvasGroup guideScreen;
    public CanvasGroup playGuideScreen;
    public CanvasGroup keyGuideScreen;

    [Header("Others")]
    public CanvasGroup settingScreen;
    private CanvasGroup currentScreen;

    [Header("Matching UI")]
    public GameObject matchPanel;
    public TextMeshProUGUI matchTimerText;

    public bool IsSingleScreenActive => currentScreen == guideScreen || currentScreen == settingScreen;
    public bool IsInGuideDetailScreen => currentScreen == playGuideScreen || currentScreen == keyGuideScreen;

    private void Start()
    {
        gameSystemManager = FindObjectOfType<GameSystemManager>();

        // 안전 장치: 컴포넌트 자동 할당
        if (startButtonImage == null && startButton != null)
            startButtonImage = startButton.GetComponent<Image>();
        if (startButtonText == null && startButton != null)
            startButtonText = startButton.GetComponentInChildren<TextMeshProUGUI>();

        DefaultMainScreen();
    }

    private void OnEnable()
    {
        // 리스너 연결
        if (startButton != null) startButton.onClick.AddListener(OnToggleMatchState);
        if (guideButton != null) guideButton.onClick.AddListener(GuideGame);
        if (optionButton != null) optionButton.onClick.AddListener(SettingGame);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
    }

    private void OnDisable()
    {
        if (startButton != null) startButton.onClick.RemoveListener(OnToggleMatchState);
        if (guideButton != null) guideButton.onClick.RemoveListener(GuideGame);
        if (optionButton != null) optionButton.onClick.RemoveListener(SettingGame);
        if (quitButton != null) quitButton.onClick.RemoveListener(QuitGame);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            GoBack();
        }

        if (gameSystemManager != null)
        {
            // 1. 버튼 상태 업데이트 (쿨타임 + 네트워크 상태 모두 고려)
            UpdateButtonState(gameSystemManager.IsMatching);

            // 2. 타이머 및 패널 업데이트
            if (gameSystemManager.IsMatching)
            {
                if (matchPanel != null && !matchPanel.activeSelf)
                    matchPanel.SetActive(true);

                if (matchTimerText != null)
                    matchTimerText.text = $"Matching...\n{gameSystemManager.MatchTime:0}sec";
            }
            else
            {
                if (matchPanel != null && matchPanel.activeSelf)
                    matchPanel.SetActive(false);
            }
        }
    }

    // 버튼 클릭 시 실행되는 함수
    public void OnToggleMatchState()
    {
        // 1. 쿨타임 중이면 클릭 무시 (광클 방지 핵심)
        if (isButtonCooldown) return;

        if (gameSystemManager == null) return;

        // 2. 쿨타임 시작
        StartCoroutine(Co_StartCooldown());

        // 3. 실제 로직 수행
        if (gameSystemManager.IsMatching)
        {
            gameSystemManager.CancelMatch();
        }
        else
        {
            gameSystemManager.StartMatch();
        }
    }

    // 쿨타임 코루틴
    private IEnumerator Co_StartCooldown()
    {
        isButtonCooldown = true;
        // 설정한 시간만큼 대기 (이 동안은 버튼이 잠김)
        yield return new WaitForSeconds(buttonCooldownTime);
        isButtonCooldown = false;
    }

    private void UpdateButtonState(bool isMatching)
    {
        var netState = PhotonNetwork.NetworkClientState;

        // "네트워크 처리 중" 이거나 "버튼 쿨타임 중"이면 Busy 상태로 간주
        bool isBusy =
            isButtonCooldown || // <-- 쿨타임 체크 추가
            netState == ClientState.Leaving ||
            netState == ClientState.Joining ||
            netState == ClientState.JoiningLobby ||
            netState == ClientState.ConnectingToMasterserver ||
            netState == ClientState.Authenticating;

        if (isBusy)
        {
            startButton.interactable = false;    // 버튼 잠금
            startButtonText.text = "Wait...";    // 텍스트 변경
            startButtonImage.color = Color.gray; // 회색 처리
            return;
        }

        // 안정적인 상태일 때
        if (isMatching)
        {
            startButton.interactable = true;
            startButtonText.text = cancelString;
            startButtonImage.color = cancelColor;
        }
        else
        {
            startButton.interactable = true;
            startButtonText.text = startString;
            startButtonImage.color = startColor;
        }
    }

    public void DefaultMainScreen()
    {
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(guideScreen, true);
        SetCanvasGroup(playGuideScreen, false);
        SetCanvasGroup(keyGuideScreen, false);
        SetCanvasGroup(settingScreen, false);

        isButtonCooldown = false; // 초기화 시 쿨타임 해제

        if (matchPanel != null) matchPanel.SetActive(false);
        currentScreen = null;
    }

    public void GuideGame()
    {
        SetCanvasGroup(guideScreens, true);
        SetCanvasGroup(guideScreen, true);
        SetCanvasGroup(playGuideScreen, false);
        SetCanvasGroup(keyGuideScreen, false);
        currentScreen = guideScreen;
    }
    public void OpenKeyGuide()
    {
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(guideScreen, false);
        SetCanvasGroup(keyGuideScreen, true);
        currentScreen = keyGuideScreen;
    }
    public void OpenPlayGuide()
    {
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(playGuideScreen, true);
        SetCanvasGroup(guideScreen, false);
        currentScreen = playGuideScreen;
    }
    public void SettingGame()
    {
        SetCanvasGroup(settingScreen, true);
        currentScreen = settingScreen;
    }
    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
    public void GoBack()
    {
        if (IsInGuideDetailScreen) GuideGame();
        else if (IsSingleScreenActive) DefaultMainScreen();
    }
    private void SetCanvasGroup(CanvasGroup canvasGroup, bool isActive)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = isActive ? 1 : 0;
        canvasGroup.interactable = isActive;
        canvasGroup.blocksRaycasts = isActive;
    }
}