using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System;
using System.Linq;

// 캐릭터 배치 페이즈의 UI를 관리합니다.
// 캐릭터 버튼, 배치 장소 버튼, 타이머, 확정 버튼 등을 담당합니다.
public class InGamePlacementUI : MonoBehaviour
{
    [Header("Manager Reference")]
    public InGamePlacementManager placementManager;

    [Header("UI Panels")]
    public GameObject placementPanel; // 배치 UI 루트 패널

    [Header("Character Buttons")]
    public Button[] characterButtons = new Button[2]; // 캐릭터 버튼 (2개)
    public Image[] characterCheckmarks = new Image[2]; // 체크마크 이미지

    [Header("Placement Slot Buttons")]
    public Button[] placementSlotButtons = new Button[InGamePlacementManager.PLACEMENT_SLOTS]; // 배치 장소 버튼 (5개)
    public GameObject[] placementSlotEffects = new GameObject[InGamePlacementManager.PLACEMENT_SLOTS]; // 배치 장소 이펙트

    [Header("UI Elements")]
    public Button confirmButton; // 확정 버튼
    public TMP_Text timerText; // 타이머 텍스트
    public TMP_Text teamSideText; // 진영 표시 텍스트

    // 내부 상태
    private int[] myCharacters;
    private InGamePlacementManager.TeamSide myTeamSide;
    private bool isPlacementConfirmed = false;

    void Awake()
    {
        if (placementManager != null)
        {
            // 이벤트 연결
            placementManager.OnTimerUpdate += UpdateTimerDisplay;
            placementManager.OnCharacterSelected += UpdateCharacterSelection;
            placementManager.OnPlacementChanged += UpdatePlacementDisplay;
            placementManager.OnConfirmationStateChanged += UpdateConfirmButton;
            placementManager.OnPlacementCompleted += FinalizePlacementUI;
        }
        else
        {
            Debug.LogError("[PlacementUI] PlacementManager가 할당되지 않았습니다!");
        }
    }

    void OnDestroy()
    {
        if (placementManager != null)
        {
            placementManager.OnTimerUpdate -= UpdateTimerDisplay;
            placementManager.OnCharacterSelected -= UpdateCharacterSelection;
            placementManager.OnPlacementChanged -= UpdatePlacementDisplay;
            placementManager.OnConfirmationStateChanged -= UpdateConfirmButton;
            placementManager.OnPlacementCompleted -= FinalizePlacementUI;
        }
    }

    // ===================================
    // 초기화
    // ===================================

    public void InitializePlacementUI(int[] characters, InGamePlacementManager.TeamSide teamSide)
    {
        Debug.Log($"[PlacementUI] UI 초기화 시작 (캐릭터: [{string.Join(", ", characters)}], 진영: {teamSide})");

        myCharacters = characters;
        myTeamSide = teamSide;

        // 배치 패널 활성화
        if (placementPanel != null)
        {
            placementPanel.SetActive(true);
        }

        // 캐릭터 버튼 설정
        SetupCharacterButtons();

        // 배치 슬롯 버튼 설정
        SetupPlacementSlotButtons();

        // 확정 버튼 설정
        SetupConfirmButton();

        // 진영 UI 업데이트
        UpdateTeamSideUI(teamSide);

        // 배치 슬롯 이펙트 활성화
        ShowPlacementSlotEffects(true);

        Debug.Log($"[PlacementUI] UI 초기화 완료");
    }

    // ===================================
    // 캐릭터 버튼 설정
    // ===================================

    private void SetupCharacterButtons()
    {
        for (int i = 0; i < characterButtons.Length && i < myCharacters.Length; i++)
        {
            int charId = myCharacters[i];
            int buttonIndex = i;

            if (characterButtons[i] != null)
            {
                // 버튼 클릭 이벤트
                characterButtons[i].onClick.RemoveAllListeners();
                characterButtons[i].onClick.AddListener(() => placementManager.HandleCharacterButtonClick(charId));

                // 버튼 활성화
                characterButtons[i].interactable = true;

                Debug.Log($"[PlacementUI] 캐릭터 버튼 {i} 설정: 캐릭터 ID {charId}");
            }

            // 체크마크 초기화
            if (i < characterCheckmarks.Length && characterCheckmarks[i] != null)
            {
                characterCheckmarks[i].gameObject.SetActive(false);
            }
        }
    }

    // ===================================
    // 배치 슬롯 버튼 설정
    // ===================================

    private void SetupPlacementSlotButtons()
    {
        for (int i = 0; i < placementSlotButtons.Length; i++)
        {
            int slotIndex = i;

            if (placementSlotButtons[i] != null)
            {
                // 버튼 클릭 이벤트
                placementSlotButtons[i].onClick.RemoveAllListeners();
                placementSlotButtons[i].onClick.AddListener(() => placementManager.HandlePlacementSlotClick(slotIndex));

                // 버튼 활성화
                placementSlotButtons[i].interactable = true;

                Debug.Log($"[PlacementUI] 배치 슬롯 버튼 {i} 설정");
            }
        }
    }

    // ===================================
    // 확정 버튼 설정
    // ===================================

    private void SetupConfirmButton()
    {
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(() => placementManager.HandleConfirmPlacement());

            // 초기 상태: 비활성화
            confirmButton.gameObject.SetActive(false);
            confirmButton.interactable = false;
        }
    }

    // ===================================
    // 타이머 업데이트
    // ===================================

    private void UpdateTimerDisplay(float timeRemaining)
    {
        if (timerText != null)
        {
            int displayTime = Mathf.CeilToInt(timeRemaining);
            timerText.text = $"Time: {displayTime}s";

            // 시간이 5초 이하면 빨간색으로 표시
            if (displayTime <= 5)
            {
                timerText.color = Color.red;
            }
            else
            {
                timerText.color = Color.white;
            }
        }
    }

    // ===================================
    // 진영 UI 업데이트
    // ===================================

    public void UpdateTeamSideUI(InGamePlacementManager.TeamSide teamSide)
    {
        myTeamSide = teamSide;

        if (teamSideText != null)
        {
            string sideText = (teamSide == InGamePlacementManager.TeamSide.Left) ? "LEFT" : "RIGHT";
            Color sideColor = (teamSide == InGamePlacementManager.TeamSide.Left) ? Color.blue : Color.red;

            teamSideText.text = $"Team: {sideText}";
            teamSideText.color = sideColor;

            Debug.Log($"[PlacementUI] 진영 UI 업데이트: {sideText}");
        }
    }

    // ===================================
    // 캐릭터 선택 상태 업데이트
    // ===================================

    private void UpdateCharacterSelection(int selectedCharacterId)
    {
        Debug.Log($"[PlacementUI] 캐릭터 선택 상태 업데이트: {selectedCharacterId}");

        // 모든 캐릭터 버튼의 선택 상태 표시
        for (int i = 0; i < characterButtons.Length && i < myCharacters.Length; i++)
        {
            int charId = myCharacters[i];
            bool isSelected = (charId == selectedCharacterId);

            if (characterButtons[i] != null)
            {
                // 선택된 버튼은 하이라이트 (예: 스케일 증가)
                characterButtons[i].transform.localScale = isSelected ? Vector3.one * 1.1f : Vector3.one;

                // 또는 색상 변경
                var colors = characterButtons[i].colors;
                colors.normalColor = isSelected ? Color.yellow : Color.white;
                characterButtons[i].colors = colors;
            }
        }
    }

    // ===================================
    // 배치 상태 업데이트
    // ===================================

    private void UpdatePlacementDisplay(Dictionary<int, int> placements)
    {
        Debug.Log($"[PlacementUI] 배치 상태 업데이트: {placements.Count}개 배치됨");

        // 체크마크 업데이트
        for (int i = 0; i < characterButtons.Length && i < myCharacters.Length; i++)
        {
            int charId = myCharacters[i];
            bool isPlaced = placements.ContainsKey(charId);

            if (i < characterCheckmarks.Length && characterCheckmarks[i] != null)
            {
                characterCheckmarks[i].gameObject.SetActive(isPlaced);

                // 확정 전에는 초록색
                if (isPlaced && !isPlacementConfirmed)
                {
                    characterCheckmarks[i].color = Color.green;
                }
            }
        }

        // TODO: 배치 슬롯에 캐릭터 아이콘 표시
        // 각 슬롯에 배치된 캐릭터 정보를 시각적으로 표시
        UpdatePlacementSlotVisuals(placements);
    }

    // 배치 슬롯 비주얼 업데이트
    private void UpdatePlacementSlotVisuals(Dictionary<int, int> placements)
    {
        // TODO: 각 슬롯에 배치된 캐릭터 아이콘 표시
        // 예: placementSlotButtons[slotIndex]의 자식에 캐릭터 이미지 추가

        foreach (var kvp in placements)
        {
            int charId = kvp.Key;
            int slotIndex = kvp.Value;

            if (slotIndex >= 0 && slotIndex < placementSlotButtons.Length)
            {
                // 배치 슬롯 버튼의 색상 변경 (임시 시각화)
                if (placementSlotButtons[slotIndex] != null)
                {
                    var img = placementSlotButtons[slotIndex].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = Color.green; // 배치됨 표시
                    }
                }

                Debug.Log($"[PlacementUI] 슬롯 {slotIndex}에 캐릭터 {charId} 표시");
            }
        }

        // 빈 슬롯은 원래 색으로
        var usedSlots = placements.Values.ToHashSet();
        for (int i = 0; i < placementSlotButtons.Length; i++)
        {
            if (!usedSlots.Contains(i) && placementSlotButtons[i] != null)
            {
                var img = placementSlotButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = Color.white; // 빈 슬롯
                }
            }
        }
    }

    // ===================================
    // 확정 버튼 상태 업데이트
    // ===================================

    private void UpdateConfirmButton(bool canConfirm)
    {
        Debug.Log($"[PlacementUI] 확정 버튼 상태: {canConfirm}");

        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(canConfirm);
            confirmButton.interactable = canConfirm;
        }
    }

    // ===================================
    // 배치 확정 후 UI 마무리
    // ===================================

    private void FinalizePlacementUI()
    {
        Debug.Log($"[PlacementUI] 배치 확정 UI 마무리");
        isPlacementConfirmed = true;

        // 모든 버튼 비활성화
        foreach (var btn in characterButtons)
        {
            if (btn != null) btn.interactable = false;
        }

        foreach (var btn in placementSlotButtons)
        {
            if (btn != null) btn.interactable = false;
        }

        // 확정 버튼 숨기기
        if (confirmButton != null)
        {
            confirmButton.gameObject.SetActive(false);
            confirmButton.interactable = false;
        }

        // 체크마크를 노란색으로 변경
        foreach (var checkmark in characterCheckmarks)
        {
            if (checkmark != null && checkmark.gameObject.activeSelf)
            {
                checkmark.color = Color.yellow;
            }
        }

        // 배치 슬롯 이펙트 비활성화
        ShowPlacementSlotEffects(false);

        Debug.Log($"[PlacementUI] 배치 UI 마무리 완료");
    }

    // ===================================
    // 배치 슬롯 이펙트 표시/숨김
    // ===================================

    private void ShowPlacementSlotEffects(bool show)
    {
        Debug.Log($"[PlacementUI] 배치 슬롯 이펙트: {(show ? "표시" : "숨김")}");

        for (int i = 0; i < placementSlotEffects.Length; i++)
        {
            if (placementSlotEffects[i] != null)
            {
                placementSlotEffects[i].SetActive(show);
            }
        }
    }

    // ===================================
    // 유틸리티
    // ===================================

    // 자동 바인딩 헬퍼 (선택사항)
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
}


