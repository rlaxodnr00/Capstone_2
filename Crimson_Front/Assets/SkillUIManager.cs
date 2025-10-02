/*
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 하단 스킬 버튼들을 관리
/// - 캐릭터 전환 시 버튼 텍스트 자동 변경
/// - 버튼 클릭 시 캐릭터 스킬 선택/취소
/// </summary>
public class SkillUIManager : MonoBehaviour
{
    [Header("스킬 버튼들 (인스펙터에서 순서대로 등록)")]
    public Button[] skillButtons;

    private ICharacterSkill currentCharacter; // 현재 활성 캐릭터의 스킬 컴포넌트

    private void Start()
    {
        // 버튼 클릭 이벤트 연결
        for (int i = 0; i < skillButtons.Length; i++)
        {
            int index = i; // 클로저 문제 방지
            skillButtons[i].onClick.AddListener(() => OnSkillButtonClicked(index));
        }
    }

    /// <summary>
    /// 현재 캐릭터 교체 → UI 갱신
    /// </summary>
    public void SetCharacter(GameObject character)
    {
        currentCharacter = character.GetComponent<ICharacterSkill>();

        if (currentCharacter == null)
        {
            Debug.LogWarning("선택된 캐릭터에 ICharacterSkill 없음!");
            HideAllButtons();
            return;
        }

        // 캐릭터 스킬 이름 가져오기
        string[] names = currentCharacter.GetSkillNames();

        // 버튼 갱신
        for (int i = 0; i < skillButtons.Length; i++)
        {
            if (i < names.Length)
            {
                skillButtons[i].gameObject.SetActive(true);
                skillButtons[i].GetComponentInChildren<Text>().text = names[i];
            }
            else
            {
                skillButtons[i].gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 버튼 클릭 → 현재 캐릭터에 스킬 토글
    /// </summary>
    private void OnSkillButtonClicked(int index)
    {
        if (currentCharacter != null)
            currentCharacter.ToggleSkill(index);
    }

    /// <summary>
    /// 캐릭터가 없을 경우 모든 버튼 숨김
    /// </summary>
    private void HideAllButtons()
    {
        foreach (var btn in skillButtons)
            btn.gameObject.SetActive(false);
    }
}
*/

// 시험용
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 스킬 UI 매니저(안전 버전)
/// - SetCharacter(character) 호출 시 현재 캐릭터의 스킬 이름을 버튼에 반영하고
///   각 버튼 OnClick을 해당 캐릭터의 ToggleSkill(index)에 바인딩한다.
/// - Text / TextMeshProUGUI 둘 다 지원.
/// - 스킬 수보다 버튼이 많으면, 남는 버튼을 숨기거나(interactable false) 처리.
/// </summary>
public class SkillUIManager : MonoBehaviour
{
    [Header("스킬 버튼들 (원하는 만큼 등록)")]
    public Button[] skillButtons;

    [Header("남는 버튼 처리 방식")]
    public bool hideExtraButtons = true;   // true: SetActive(false), false: interactable=false 로만 처리

    [Header("시작 시 자동 바인딩(시험용)")]
    public GameObject defaultCharacter;    // 씬 시작 시 자동 SetCharacter() 하고 싶으면 지정

    private ICharacterSkill currentSkill;
    private GameObject currentCharacterObj;

    private void Start()
    {
        // 시작 때 기본 캐릭터를 자동 바인딩하고 싶을 때만 사용
        if (defaultCharacter != null)
        {
            SetCharacter(defaultCharacter);
        }
        else
        {
            // 버튼을 일단 모두 숨김/비활성로 시작 (선택)
            HideOrDisableAllButtons();
        }
    }

    /// <summary>
    /// 현재 조종 캐릭터 지정 + 버튼 라벨/리스너 갱신
    /// CharacterManager 또는 초기화 코드에서 반드시 호출.
    /// </summary>
    public void SetCharacter(GameObject character)
    {
        if (character == null)
        {
            Debug.LogWarning("[SkillUIManager] SetCharacter(null)");
            HideOrDisableAllButtons();
            currentSkill = null;
            currentCharacterObj = null;
            return;
        }

        currentCharacterObj = character;

        // 1) ICharacterSkill 검색 (루트 → 자식(비활성 포함))
        currentSkill = character.GetComponent<ICharacterSkill>();
        if (currentSkill == null)
            currentSkill = character.GetComponentInChildren<ICharacterSkill>(true);

        if (currentSkill == null)
        {
            Debug.LogWarning($"[SkillUIManager] '{character.name}' 에 ICharacterSkill 컴포넌트가 없습니다.");
            HideOrDisableAllButtons();
            return;
        }

        // 2) 스킬 이름 목록
        string[] names = currentSkill.GetSkillNames();
        if (names == null || names.Length == 0)
        {
            Debug.LogWarning($"[SkillUIManager] '{character.name}' 의 GetSkillNames() 결과가 비었습니다.");
            HideOrDisableAllButtons();
            return;
        }

        // 3) 버튼 바인딩/라벨 갱신
        for (int i = 0; i < skillButtons.Length; i++)
        {
            var btn = skillButtons[i];
            if (btn == null) continue;

            if (i < names.Length)
            {
                if (hideExtraButtons) btn.gameObject.SetActive(true);
                btn.interactable = true;

                // 기존 리스너 제거(중복 방지)
                btn.onClick.RemoveAllListeners();

                // 인덱스 캡처
                int index = i;
                btn.onClick.AddListener(() =>
                {
                    // 버튼은 "토글만" — 발사는 애니메이션 타이밍에만
                    currentSkill.ToggleSkill(index);
                });

                // 라벨 텍스트(TMP/UGUI 자동 탐지)
                SetButtonLabel(btn, names[i]);
            }
            else
            {
                // 남는 버튼 처리
                if (hideExtraButtons)
                {
                    btn.gameObject.SetActive(false);
                }
                else
                {
                    btn.interactable = false;
                    SetButtonLabel(btn, ""); // 라벨 비움(선택)
                }

                // 기존 리스너 제거
                btn.onClick.RemoveAllListeners();
            }
        }

        // 버튼 개수가 스킬 수보다 적은 경우 경고
        if (skillButtons.Length < names.Length)
        {
            Debug.LogWarning($"[SkillUIManager] 버튼({skillButtons.Length}) < 스킬 수({names.Length}). 일부 스킬이 표시되지 않습니다.");
        }
    }

    /// <summary>버튼 라벨을 Text 또는 TMP로 설정</summary>
    private void SetButtonLabel(Button btn, string text)
    {
        // TextMeshPro 우선
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null)
        {
            tmp.text = text;
            return;
        }

        // 그 다음 기본 UGUI Text
        var ugui = btn.GetComponentInChildren<Text>(true);
        if (ugui != null)
        {
            ugui.text = text;
            return;
        }

        // 라벨이 아예 없으면 로그 (선택)
        // Debug.Log($"[SkillUIManager] '{btn.name}' 버튼에 텍스트 컴포넌트가 없습니다.");
    }

    /// <summary>모든 버튼 숨기거나 비활성화</summary>
    private void HideOrDisableAllButtons()
    {
        foreach (var btn in skillButtons)
        {
            if (btn == null) continue;
            if (hideExtraButtons) btn.gameObject.SetActive(false);
            else btn.interactable = false;
        }
    }
}
