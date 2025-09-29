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
