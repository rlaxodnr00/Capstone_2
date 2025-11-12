using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class SkillUIManager : MonoBehaviour
{
    [Header("스킬 버튼들 (원하는 만큼 등록)")]
    public Button[] skillButtons;

    [Header("캐릭터 전환 (선택 사항)")]
    public CharacterManager characterManager;
    public Button switchCharacterButton;

    [Header("UI 참조")]
    public APBar apBar; // AP 바 UI
    public bool hideExtraButtons = true;

    [Header("시작 시 자동 바인딩(시험용)")]
    public GameObject defaultCharacter;

    private ICharacterSkill currentSkill;
    private GameObject currentCharacterObj;
    private CharacterAP currentCharacterAP;
    private FeedbackMessageUI feedbackMessageUI;

    private void Start()
    {
        if (defaultCharacter != null) SetCharacter(defaultCharacter);
        else HideOrDisableAllButtons(); // defaultCharacter는 이제 사용되지 않지만, 호환성을 위해 남겨둡니다.

        // 캐릭터 전환 버튼이 할당되어 있으면 리스너를 추가합니다.
        if (switchCharacterButton != null && characterManager != null)
        {
            switchCharacterButton.onClick.AddListener(characterManager.SwitchToNextCharacter);
        }

        // 씬에서 FeedbackMessageUI를 자동으로 찾습니다.
        if (feedbackMessageUI == null)
        {
            feedbackMessageUI = FindFirstObjectByType<FeedbackMessageUI>();
        }
    }

    public void SetCharacter(GameObject character)
    {
        // 이전 캐릭터의 AP 이벤트 구독 해제
        UnsubscribeAPEvents();

        if (character == null)
        {
            Debug.LogWarning("[SkillUIManager] SetCharacter가 null로 호출되어 UI를 초기화합니다.");
            HideOrDisableAllButtons();
            apBar?.SetTarget(null);
            currentSkill = null;
            currentCharacterObj = null;
            return;
        }

        currentCharacterObj = character;

        // ICharacterSkill 검색
        currentSkill = character.GetComponent<ICharacterSkill>();
        if (currentSkill == null) currentSkill = character.GetComponentInChildren<ICharacterSkill>(true);

        if (currentSkill == null)
        {
            Debug.LogError($"[SkillUIManager] 캐릭터 '{character.name}'에서 ICharacterSkill을 구현한 스킬 스크립트를 찾을 수 없습니다! 캐릭터 프리팹을 확인하세요.");
            HideOrDisableAllButtons();
            apBar?.SetTarget(null);
            return;
        }

        // AP 바 설정
        currentCharacterAP = character.GetComponent<CharacterAP>();
        if (apBar != null)
        {
            apBar.SetTarget(currentCharacterAP);
        }
        SubscribeAPEvents();

        // 스킬 이름 목록
        string[] skillNames = currentSkill.GetSkillNames() ?? new string[0];

        // 버튼 라벨 구성: [기본공격] + [스킬들...]
        List<string> finalNames = new List<string>(1 + skillNames.Length);
        finalNames.Add("기본공격");       // 0번
        finalNames.AddRange(skillNames);  // 1..N

        // 버튼 바인딩
        for (int i = 0; i < skillButtons.Length; i++)
        {
            var btn = skillButtons[i];
            if (!btn) continue;

            if (i < finalNames.Count)
            {
                if (hideExtraButtons) btn.gameObject.SetActive(true);
                btn.interactable = true;
                btn.onClick.RemoveAllListeners();

                int index = i; // 캡처

                if (index == 0)
                {
                    // 0번 = 기본공격
                    btn.onClick.AddListener(() =>
                    {
                        currentSkill.ExecuteBasicAttack();
                    });
                }
                else
                {
                    // 그 외 = 스킬(인덱스 보정: 버튼 i -> 스킬 i-1)
                    btn.onClick.AddListener(() =>
                    {
                        currentSkill.ExecuteSkill(index - 1);
                    });
                }

                SetButtonLabel(btn, finalNames[i]);
            }
            else
            {
                if (hideExtraButtons) btn.gameObject.SetActive(false);
                else
                {
                    btn.interactable = false;
                    SetButtonLabel(btn, "");
                }
                btn.onClick.RemoveAllListeners();
            }
        }

        if (skillButtons.Length < finalNames.Count)
        {
            Debug.LogWarning($"[SkillUIManager] 버튼({skillButtons.Length}) < 표시 항목({finalNames.Count})");
        }
    }

    private void SubscribeAPEvents()
    {
        if (currentCharacterAP != null && feedbackMessageUI != null)
        {
            currentCharacterAP.OnInsufficientAP += HandleInsufficientAP;
        }
    }

    private void UnsubscribeAPEvents()
    {
        if (currentCharacterAP != null && feedbackMessageUI != null)
        {
            currentCharacterAP.OnInsufficientAP -= HandleInsufficientAP;
        }
    }

    private void HandleInsufficientAP()
    {
        if (feedbackMessageUI != null)
        {
            feedbackMessageUI.ShowMessage("AP가 부족합니다!");
        }
    }

    private void SetButtonLabel(Button btn, string text)
    {
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp) { tmp.text = text; return; }

        var ugui = btn.GetComponentInChildren<Text>(true);
        if (ugui) { ugui.text = text; return; }
    }

    private void HideOrDisableAllButtons()
    {
        foreach (var btn in skillButtons)
        {
            if (!btn) continue;
            if (hideExtraButtons) btn.gameObject.SetActive(false);
            else btn.interactable = false;
        }
    }
}
