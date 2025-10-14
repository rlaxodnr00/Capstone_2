using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;
public class MainMenu : MonoBehaviour
{

    // GameSystemManager에 접근하기 위한 변수
    private GameSystemManager gameSystemManager;


    [Header("Main Buttons")]     // 리스너 이용 방식을 사용중이라 사용하지 않음
    public Button startButton;   // 인스펙터에서 드래그
    public Button guideButton;   // 인스펙터에서 드래그
    public Button optionButton;  // 인스펙터에서 드래그
    public Button quitButton;    // 인스펙터에서 드래그

    /*
    public GameObject gameStart; //start 버튼 연결
    public GameObject gameGuide; //guide 버튼 연결
    public GameObject gameOption; //option 버튼 연결
    public GameObject gameQuit; //quit 버튼 연결
    */

    [Header("Guide Screens")]
    public CanvasGroup guideScreens; //가이드 스크린 부모
    public CanvasGroup guideScreen;
    public CanvasGroup playGuideScreen;
    public CanvasGroup keyGuideScreen;


    [Header("Others")]
    public CanvasGroup settingScreen;
    private CanvasGroup currentScreen; //화면저장용

    [Header("Matching UI")]
    public GameObject matchPanel;   // 매칭 패널(숨김 상태로 시작)
    public TextMeshProUGUI matchTimerText; //매칭 시간 표시
    public Button matchCancelButton; //매칭 취소 버튼

    [Header("코드 간략화")]
    public bool IsSingleScreenActive => currentScreen == guideScreen || currentScreen == settingScreen; //메인화면 + 1
    public bool IsInGuideDetailScreen => currentScreen == playGuideScreen || currentScreen == keyGuideScreen; // 가이드 세부 화면


    
    private void Start()
    {
        // 씬에서 GameSystemManager를 찾아 연결
        gameSystemManager = FindObjectOfType<GameSystemManager>();
        if (gameSystemManager == null)
        {
            Debug.LogError("GameSystemManager가 씬에 없습니다");
        }

        //Time.timeScale = 1f; // 다시 정상 시간 흐름으로 복구하여 버튼 클릭 가능하게 / 왜 없어도 잘됨
        DefaultMainScreen();


    }

    private void OnEnable()
    {
        // 버튼 이벤트 바인딩
        if (startButton != null) startButton.onClick.AddListener(OnStartMatch);
        if (matchCancelButton != null) matchCancelButton.onClick.AddListener(OnCancelMatch);
        if (guideButton != null) guideButton.onClick.AddListener(GuideGame);
        if (optionButton != null) optionButton.onClick.AddListener(SettingGame);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
    }

    private void OnDisable()
    {
        // 버튼 이벤트 해제 (중복 방지)
        if (startButton != null) startButton.onClick.RemoveListener(OnStartMatch);
        if (matchCancelButton != null) matchCancelButton.onClick.RemoveListener(OnCancelMatch);
        if (guideButton != null) guideButton.onClick.RemoveListener(GuideGame);
        if (optionButton != null) optionButton.onClick.RemoveListener(SettingGame);
        if (quitButton != null) quitButton.onClick.RemoveListener(QuitGame);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) //ESC 키로 뒤로가기
        {
            GoBack();
            //Debug.Log("GoBack 실행");
        }

        // 매칭 중일 때만 UI 업데이트
        if (gameSystemManager != null && gameSystemManager.IsMatching)
        {
            if (matchTimerText != null)
                matchTimerText.text = $"matching...\n{gameSystemManager.MatchTime:0}sec";
        }
    }

    public void DefaultMainScreen()
    {
        //초기 UI 상태
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(guideScreen, true);
        SetCanvasGroup(playGuideScreen, false);
        SetCanvasGroup(keyGuideScreen, false);
        SetCanvasGroup(settingScreen, false);
        if (matchPanel != null) matchPanel.SetActive(false);
        currentScreen = null;
    }

    public void StartGame()
    {
        OnStartMatch();
    }

    public void GuideGame() //가이드 오픈
    {
        SetCanvasGroup(guideScreens, true); //가이드 화면 활성화
        SetCanvasGroup(guideScreen, true);
        SetCanvasGroup(playGuideScreen, false);
        SetCanvasGroup(keyGuideScreen, false);
        currentScreen = guideScreen;  // 현재 화면 = 가이드 화면으로 설정
        Debug.Log("GuideGame currentScreen : " + currentScreen);
    }

    public void OpenKeyGuide() //키 가이드 오픈
    {
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(guideScreen, false);
        SetCanvasGroup(keyGuideScreen, true);
        currentScreen = keyGuideScreen;  // 현재 화면 =  키 가이드 화면으로 설정
        Debug.Log("OpenKeyGuide currentScreen : " + currentScreen);
    }

    public void OpenPlayGuide() //플레이 가이드 오픈
    {
        SetCanvasGroup(guideScreens, false);
        SetCanvasGroup(playGuideScreen, true);
        SetCanvasGroup(guideScreen, false);
        currentScreen = playGuideScreen; // 현재 화면 = 플레이 가이드 화면으로 설정
        Debug.Log("OpenPlayGuide currentScreen : " + currentScreen);
    }


    public void SettingGame()
    {
        SetCanvasGroup(settingScreen, true); //설정 화면 활성화
        currentScreen = settingScreen;
        Debug.Log("OpenPlayGuide currentScreen : " + currentScreen);
    }

    public void QuitGame()
    {
        Debug.Log("게임 종료");
        Application.Quit();


        // 유니티 에디터에서는 종료되지 않으므로, 아래 코드 추가 가능 (에디터에서만 실행)
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif

    }


    public void GoBack()
    {
        //플레이 가이드 or 키 가이드의 경우 가이드 화면으로 돌아감
        if (IsInGuideDetailScreen)
        {
            GuideGame();
            Debug.Log("GoBack if currentScreen : " + currentScreen);
        }

        //가이드 화면, 설정 화면에서 뒤로 갈 시(메인화면으로 갈 경우)
        else if (IsSingleScreenActive)
        {
            DefaultMainScreen();
            Debug.Log("GoBack elif currentScreen : " + currentScreen);
        }
    }

    private void SetCanvasGroup(CanvasGroup canvasGroup, bool isActive)
    {
        if (canvasGroup == null) return;
        canvasGroup.alpha = isActive ? 1 : 0; //투명도 조절
        canvasGroup.interactable = isActive; //상호작용 on / off
        canvasGroup.blocksRaycasts = isActive; //raycast 활성 / 비활성화
    }



    void OnStartMatch() // 시작 버튼 클릭 시
    {
        if (gameSystemManager != null)
        {
            // 매칭 패널을 활성화하는 UI 로직은 MainMenu에 남겨둡니다.
            if (matchPanel != null) matchPanel.SetActive(true);

            // 실제 매칭 시작은 GameSystemManager에게 위임
            gameSystemManager.StartMatch();
        }
    }


    void OnCancelMatch() // 취소 버튼 클릭 시
    {
        if (gameSystemManager != null)
        {
            // 매칭 패널 비활성화
            if (matchPanel != null) matchPanel.SetActive(false);

            // 실제 매칭 취소는 GameSystemManager에게 위임
            gameSystemManager.CancelMatch();
        }
    }
}
