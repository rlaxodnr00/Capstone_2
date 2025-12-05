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
    // public Button switchCharacterButton; // 한 턴에 한 캐릭터만 조종하므로 캐릭터 전환 버튼은 제거

    [Header("UI 참조")]
    public APBar apBar; // AP 바 UI
    public CF_BattleUIController battleUIController; // [추가] 배틀 UI 컨트롤러 참조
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

        // 씬에서 FeedbackMessageUI를 자동으로 찾습니다.
        if (feedbackMessageUI == null)
        {
            feedbackMessageUI = FindFirstObjectByType<FeedbackMessageUI>();
        }

        // [추가] 배틀 UI 컨트롤러 자동 찾기
        if (battleUIController == null)
        {
            battleUIController = FindFirstObjectByType<CF_BattleUIController>();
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

        // AP 바 설정
        currentCharacterAP = character.GetComponent<CharacterAP>();
        if (apBar != null)
        {
            apBar.SetTarget(currentCharacterAP);
        }
        SubscribeAPEvents();

        // [문제 해결] ICharacterSkill이 없으면 (상대방 캐릭터 등) 버튼을 숨기고 종료합니다.
        if (currentSkill == null)
        {
            // Debug.LogWarning($"[SkillUIManager] 캐릭터 '{character.name}'에서 ICharacterSkill을 찾을 수 없습니다. (상대방 캐릭터일 수 있음)");
            HideOrDisableAllButtons();
            return;
        }



        // 스킬 아이콘 목록
        Sprite basicAttackIcon = currentSkill.GetBasicAttackIcon();
        Sprite[] skillIcons = currentSkill.GetSkillIcons() ?? new Sprite[0];

        // 버튼에 표시할 아이콘 목록 구성
        List<Sprite> finalIcons = new List<Sprite>(1 + skillIcons.Length) { basicAttackIcon };
        finalIcons.AddRange(skillIcons);

        // 버튼 바인딩
        for (int i = 0; i < skillButtons.Length; i++)
        {
            var btn = skillButtons[i];
            if (!btn) continue;

            if (i < finalIcons.Count)
            {
                if (hideExtraButtons) btn.gameObject.SetActive(true);
                btn.interactable = true;
                btn.onClick.RemoveAllListeners();

                int index = i; // 캡처

                if (index == 0)
                {
                    // 0번 = 기본공격
                    btn.onClick.AddListener(() => {
                        // [수정] 미니게임 시작 전에 AP 검사
                        int requiredAP = currentSkill.GetBasicAttackAPCost();
                        if (currentCharacterAP == null || !currentCharacterAP.HasEnoughAP(requiredAP))
                        {
                            // AP 부족 시 아무런 반응 없이 종료 (메시지 표시 안 함)
                            return;
                        }

                        // 기본 공격이 원거리인지 확인하고 공격 흐름 시작
                        bool isRanged = currentSkill.IsRangedAttack(false, -1);
                        AttackFlowManager.Instance.StartFlow(currentSkill, currentCharacterObj.transform, isRanged, 
                            (angle, power) => {
                                // [수정] AP 소모 로직 추가 (미니게임 완료 후)
                                if (currentCharacterAP != null && currentCharacterAP.ConsumeAP(requiredAP))
                                {
                                    currentSkill.ExecuteBasicAttack(angle, power); // 공격 정보 저장
                                }
                                else
                                {
                                    // 미니게임 진행 중 AP가 부족해진 경우 (드문 경우)
                                    Debug.LogWarning("미니게임 완료 후 AP가 부족하여 공격을 실행할 수 없습니다.");
                                }
                            },
                            currentCharacterAP, requiredAP); // [추가] AP 체크를 위한 정보 전달
                    });
                }
                else
                {
                    // 그 외 = 스킬(인덱스 보정: 버튼 i -> 스킬 i-1)
                    int skillIndex = index - 1;
                    btn.onClick.AddListener(() => {
                        // [수정] 미니게임 시작 전에 AP 검사
                        int requiredAP = currentSkill.GetSkillAPCost(skillIndex);
                        if (currentCharacterAP == null || !currentCharacterAP.HasEnoughAP(requiredAP))
                        {
                            // AP 부족 시 아무런 반응 없이 종료 (메시지 표시 안 함)
                            return;
                        }

                        // 해당 스킬이 원거리인지 확인하고 공격 흐름 시작
                        bool isRanged = currentSkill.IsRangedAttack(true, skillIndex);
                        AttackFlowManager.Instance.StartFlow(currentSkill, currentCharacterObj.transform, isRanged, 
                            (angle, power) => {
                                // [수정] AP 소모 로직 추가 (미니게임 완료 후)
                                if (currentCharacterAP != null && currentCharacterAP.ConsumeAP(requiredAP))
                                {
                                    currentSkill.ExecuteSkill(skillIndex, angle, power); // 공격 정보 저장
                                }
                                else
                                {
                                    // 미니게임 진행 중 AP가 부족해진 경우 (드문 경우)
                                    Debug.LogWarning("미니게임 완료 후 AP가 부족하여 스킬을 실행할 수 없습니다.");
                                }
                            },
                            currentCharacterAP, requiredAP); // [추가] AP 체크를 위한 정보 전달
                    });
                }

                SetButtonImage(btn, finalIcons[i]);
            }
            else
            {
                if (hideExtraButtons) btn.gameObject.SetActive(false);
                else
                {
                    btn.interactable = false;
                    SetButtonLabel(btn, "");
                    SetButtonImage(btn, null); // 사용하지 않는 버튼 이미지 초기화
                }
                btn.onClick.RemoveAllListeners();
            }
        }
        if (skillButtons.Length < finalIcons.Count)
        {
            Debug.LogWarning($"[SkillUIManager] 버튼({skillButtons.Length}) < 표시 항목({finalIcons.Count})");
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
    private void SetButtonImage(Button btn, Sprite icon)
    {
        // 1. 버튼의 Image 컴포넌트에 아이콘 설정
        var btnImage = btn.GetComponent<Image>();
        if (btnImage != null)
        {
            btnImage.sprite = icon;
        }

        // 2. 버튼 하위의 텍스트는 비활성화 (아이콘만 보이도록)
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp) tmp.gameObject.SetActive(false);
        var ugui = btn.GetComponentInChildren<Text>(true);
        if (ugui) ugui.gameObject.SetActive(false);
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
