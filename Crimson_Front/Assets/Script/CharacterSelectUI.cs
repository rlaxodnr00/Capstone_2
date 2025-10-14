using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System;
using System.Linq;
using TMPro;


// 캐릭터 선택 화면의 버튼/체크마크/타이머 등 UI를 관리합니다.
public class CharacterSelectUI : MonoBehaviour
{
    [Header("Manager Reference")]
    private GameSceneManager _manager; // 같은 오브젝트의 GameSceneManager를 참조합니다.

    [Header("Character Selection Elements")]
    public Button[] characterSelectionButtons = new Button[5]; // 캐릭터 선택 버튼 5개
    public Image[] characterCheckmarks = new Image[5]; // 각 캐릭터의 '선택됨' 체크마크 이미지 (ButtonXTextCheckImg를 할당해야 합니다)
    public Button selectionConfirmButton; // 선택 확정 버튼

    [Header("UI Panel & Text")]
    public TMP_Text loadingStatusText; // 로딩 상태 텍스트
    public GameObject loadingPanel; // 로딩 패널
    public GameObject characterSelectPanel; // 캐릭터 선택 패널

    [Header("Timer Display")]
    public TMP_Text timerText; // 남은 시간 텍스트

    // 내부 상태: 선택 확정 여부 추적
    private bool isLocalSelectionConfirmed = false;

    // 내부 유틸: 자식/손자까지 이름 접미사로 탐색
    private static Transform FindDeepChildBySuffix(Transform parent, string nameSuffix)
    {
        if (parent == null) return null;
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child == null) continue;
            if (child.name.EndsWith(nameSuffix, StringComparison.Ordinal))
            {
                return child;
            }
        }
        return null;
    }

    void Awake()
    {
        _manager = GetComponent<GameSceneManager>();
        if(_manager != null)
        {
            // 매니저 → UI 이벤트 연결
            _manager.OnTimerUpdate += UpdateTimerDisplay; // 타이머 갱신
            _manager.OnLoadingStatusUpdated += UpdateLoadingStatusText; // 로딩 상태 갱신
            _manager.OnSelectionChanged += UpdateCharacterUI;
            _manager.OnConfirmationStateChanged += UpdateConfirmButtonUI;
            _manager.OnSelectionCompleted += FinalizeSelectionUI;
        }
        else if (_manager == null)
        {
            Debug.LogError("CharacterSelectUI: 같은 오브젝트에 GameSceneManager가 필요합니다.");
        }

        // 누락된 레퍼런스 자동 바인딩 (구조 유지)
        // 1) 확정 버튼
        if (selectionConfirmButton == null && characterSelectPanel != null)
        {
            var confirmTf = FindDeepChildBySuffix(characterSelectPanel.transform, "ConfirmButton");
            if (confirmTf != null) selectionConfirmButton = confirmTf.GetComponent<Button>();
        }
        // 2) 타이머 텍스트
        if (timerText == null && characterSelectPanel != null)
        {
            var timerTf = FindDeepChildBySuffix(characterSelectPanel.transform, "TimerText");
            if (timerTf != null) timerText = timerTf.GetComponent<TMP_Text>();
        }
        // 3) 캐릭터 버튼 배열
        for (int i = 0; i < characterSelectionButtons.Length; i++)
        {
            if (characterSelectionButtons[i] == null && characterSelectPanel != null)
            {
                var btnTf = FindDeepChildBySuffix(characterSelectPanel.transform, $"Button{i + 1}");
                if (btnTf != null) characterSelectionButtons[i] = btnTf.GetComponent<Button>();
            }
        }
        // 4) 체크마크 이미지 배열 (각 버튼 하위의 *CheckImg 명칭 자손을 탐색)
        for (int i = 0; i < characterCheckmarks.Length; i++)
        {
            if (characterCheckmarks[i] == null && characterSelectPanel != null)
            {
                var btnTf = FindDeepChildBySuffix(characterSelectPanel.transform, $"Button{i + 1}");
                if (btnTf != null)
                {
                    var checkTf = FindDeepChildBySuffix(btnTf, "CheckImg");
                    if (checkTf != null) characterCheckmarks[i] = checkTf.GetComponent<Image>();
                }
            }
        }

        // 확정 버튼 클릭 → 매니저에 위임
        if (_manager != null && selectionConfirmButton != null)
        {
            selectionConfirmButton.onClick.AddListener(_manager.HandleSelectionConfirm);
            // 시작 시 비가시/비활성로 초기화
            selectionConfirmButton.gameObject.SetActive(false);
            selectionConfirmButton.interactable = false;
        }

        // 캐릭터 버튼 초기 설정 (클릭 시 매니저 입력 핸들러 호출)
        for (int i = 0; i < characterSelectionButtons.Length; i++)
        {
            int charId = i + 1;
            if (characterSelectionButtons[i] != null && _manager != null)
            {
                characterSelectionButtons[i].onClick.AddListener(() => _manager.HandleCharacterSelectInput(charId));
            }
            if (i < characterCheckmarks.Length && characterCheckmarks[i] != null)
            {
                characterCheckmarks[i].gameObject.SetActive(false); // 체크마크 숨김
            }
        }

    }

    void OnDestroy()
    {
        // 이벤트 구독 해제
        if (_manager != null)
        {
            _manager.OnTimerUpdate -= UpdateTimerDisplay;
            _manager.OnLoadingStatusUpdated -= UpdateLoadingStatusText;
            _manager.OnSelectionChanged -= UpdateCharacterUI;
            _manager.OnConfirmationStateChanged -= UpdateConfirmButtonUI;
            _manager.OnSelectionCompleted -= FinalizeSelectionUI;
        }
        if (_manager != null && selectionConfirmButton != null)
        {
            selectionConfirmButton.onClick.RemoveListener(_manager.HandleSelectionConfirm);
        }
    }

    // 매니저에서 전달받은 로딩 인원/총 인원을 텍스트로 표시
    private void UpdateLoadingStatusText(int readyCount, int totalCount)
    {
        Debug.Log($"[UI] 로딩 상태 UI 업데이트: {readyCount}/{totalCount}");

        // 로딩 텍스트에 마지막 점 애니메이션을 유지
        string currentText = loadingStatusText.text;
        string dots = "";
        if (currentText.Contains("."))
        {
            // 기존 점("...") 부분 추출
            dots = currentText.Substring(currentText.LastIndexOf('.')).Trim();
        }

        loadingStatusText.text = $"Loading {readyCount}/{totalCount} {dots}";

        // 필요 시: loadingStatusText.text = $"Loading {readyCount}/{totalCount}";
    }


    private void UpdateTimerDisplay(float timeRemaining)
    {
        // 남은 시간을 UI에 표시 (매 프레임 호출되므로 로그는 정수 변화 시에만)
        int displayTime = Mathf.CeilToInt(timeRemaining);
        timerText.text = $"Time : {displayTime}";

        // 1초 단위로만 로그 출력 (매 프레임 로그는 너무 많음)
        if (timeRemaining > 0 && displayTime != Mathf.CeilToInt(timeRemaining + Time.deltaTime))
        {
            //Debug.Log($"[UI] 타이머 업데이트: {displayTime}초 남음");
        }
    }



    // 매니저에서 현재 선택된 캐릭터 목록을 받아 체크마크를 갱신
    private void UpdateCharacterUI(List<int> selectedIDs)
    {
        Debug.Log($"[UI] 캐릭터 선택 UI 업데이트 (선택된 ID: [{string.Join(", ", selectedIDs)}], 확정 여부: {isLocalSelectionConfirmed})");

        for (int i = 0; i < characterCheckmarks.Length; i++)
        {
            int charId = i + 1;
            bool isSelected = selectedIDs.Contains(charId);

            if (characterCheckmarks[i] != null)
            {
                characterCheckmarks[i].gameObject.SetActive(isSelected);

                // 확정 전에는 초록색, 확정 후에는 FinalizeSelectionUI에서 노란색 처리
                if (isSelected && !isLocalSelectionConfirmed)
                {
                    characterCheckmarks[i].color = Color.green;
                    Debug.Log($"[UI] 캐릭터 {charId} 체크마크 활성화 (색상: 초록색)");
                }
            }
        }
    }


    // 매니저에서 확정 가능 여부를 받아 확정 버튼 UI 갱신
    private void UpdateConfirmButtonUI(bool canConfirm)
    {
        if (selectionConfirmButton == null) return;

        Debug.Log($"[UI] 확정 버튼 UI 업데이트 (활성화: {canConfirm})");

        // 2개 선택 시에만 버튼 표시/활성화
        selectionConfirmButton.gameObject.SetActive(canConfirm);
        selectionConfirmButton.interactable = canConfirm;
    }


    // 선택 확정 후 UI 마무리 처리 (버튼 비활성 등)
    public void FinalizeSelectionUI()
    {
        Debug.Log($"[UI] 선택 확정 UI 마무리 시작 (로컬 확정 플래그 설정)");
        isLocalSelectionConfirmed = true;

        // 캐릭터 버튼 비활성화
        Debug.Log($"[UI] 모든 캐릭터 선택 버튼 비활성화");
        foreach (var button in characterSelectionButtons)
        {
            if (button != null) button.interactable = false;
        }

        // 확정 버튼 숨기기
        if (selectionConfirmButton != null)
        {
            Debug.Log($"[UI] 확정 버튼 숨기기");
            selectionConfirmButton.gameObject.SetActive(false);
            selectionConfirmButton.interactable = false;
        }

        // 선택된 캐릭터의 체크마크 색상을 노란색으로 변경
        int yellowCount = 0;
        for (int i = 0; i < characterCheckmarks.Length; i++)
        {
            if (characterCheckmarks[i] != null && characterCheckmarks[i].gameObject.activeSelf)
            {
                characterCheckmarks[i].color = Color.yellow;
                yellowCount++;
                Debug.Log($"[UI] 캐릭터 {i+1} 체크마크 색상 변경 (초록색 → 노란색)");
            }
        }
        Debug.Log($"[UI] ✓ UI 마무리 완료 (노란색 체크마크 {yellowCount}개)");
    }

}
