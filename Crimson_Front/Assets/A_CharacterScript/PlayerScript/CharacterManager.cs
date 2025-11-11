using UnityEngine;

/// <summary>
/// 캐릭터 전환을 관리하는 매니저
/// - 버튼 클릭 시 SwitchCharacter() 호출
/// - 선택된 캐릭터만 활성화
/// - SkillUIManager에 현재 캐릭터를 알려줌
/// </summary>
public class CharacterManager : MonoBehaviour
{
    [Header("플레이 가능한 캐릭터들 (순서 중요!)")]
    public GameObject[] characters;

    [Header("UI 매니저 참조")]
    public SkillUIManager skillUIManager;
    public JumpButtonTrigger jumpButtonTrigger; // 점프 버튼 참조 (자동으로 찾음)

    private int currentIndex = 0;

    private void Start()
    {
        // 씬에서 JumpButtonTrigger를 자동으로 찾아서 할당합니다.
        if (jumpButtonTrigger == null)
        {
            jumpButtonTrigger = FindFirstObjectByType<JumpButtonTrigger>();
        }

        SetActiveCharacter(0); // 시작 시 첫 캐릭터 활성화
    }

    /// <summary>
    /// 버튼 이벤트에서 호출
    /// </summary>
    public void SwitchCharacter(int index)
    {
        if (index < 0 || index >= characters.Length) return;
        SetActiveCharacter(index);
    }

    /// <summary>
    /// 다음 캐릭터로 순환하며 전환합니다.
    /// </summary>
    public void SwitchToNextCharacter()
    {
        int nextIndex = (currentIndex + 1) % characters.Length;
        SetActiveCharacter(nextIndex);
    }

    private void SetActiveCharacter(int index)
    {
        // 모든 캐릭터 끄고 선택된 캐릭터만 켜기
        for (int i = 0; i < characters.Length; i++)
            characters[i].SetActive(i == index);

        currentIndex = index;

        // UI 매니저에 현재 캐릭터 연결
        skillUIManager.SetCharacter(characters[index]);

        // 점프 버튼에 현재 캐릭터의 컨트롤러 연결
        if (jumpButtonTrigger != null)
        {
            var controller = characters[index].GetComponent<CharacterController2D>();
            jumpButtonTrigger.controller = controller;
        }
    }
}
