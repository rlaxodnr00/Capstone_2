using System.Collections.Generic;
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
    private List<GameObject> localPlayerCharacters = new List<GameObject>();

    [Header("UI 매니저 참조")]
    public SkillUIManager skillUIManager;
    public JumpButtonTrigger jumpButtonTrigger; // 점프 버튼 참조 (자동으로 찾음)
    private BattleCamera battleCamera; // [추가] 배틀 카메라 참조

    private int currentIndex = 0;

    private void Start()
    {        
        // CharacterManager는 BattleManager에 의해 초기화되므로, Start에서는 아무것도 하지 않습니다.
        // BattleManager가 캐릭터 스폰 후 Initialize()를 호출할 것입니다.
    }

    /// <summary>
    /// BattleManager에 의해 호출되어 로컬 플레이어의 캐릭터들을 설정합니다.
    /// </summary>
    /// <param name="charactersToManage">로컬 플레이어가 소유한 캐릭터 GameObject 리스트</param>
    public void Initialize(List<GameObject> charactersToManage)
    {
        if (charactersToManage == null || charactersToManage.Count == 0)
        {
            Debug.LogError("[CharacterManager] 초기화할 캐릭터가 없습니다!");
            enabled = false; // 캐릭터가 없으면 매니저 비활성화
            return;
        }

        localPlayerCharacters = charactersToManage;
        currentIndex = 0; // 첫 번째 캐릭터로 시작

        // 씬에서 JumpButtonTrigger를 자동으로 찾아서 할당합니다.
        if (jumpButtonTrigger == null)
        {
            jumpButtonTrigger = FindFirstObjectByType<JumpButtonTrigger>();
        }

        // [추가] 씬에서 BattleCamera를 자동으로 찾아서 할당합니다.
        if (battleCamera == null)
        {
            battleCamera = FindFirstObjectByType<BattleCamera>();
        }

        // 첫 캐릭터 활성화 및 UI 업데이트
        SetActiveCharacter(currentIndex);
        Debug.Log($"[CharacterManager] {localPlayerCharacters.Count}개의 캐릭터로 초기화 완료. 첫 캐릭터: {localPlayerCharacters[currentIndex].name}");
    }

    /// <summary>
    /// 버튼 이벤트에서 호출
    /// </summary>
    public void SwitchCharacter(int index)
    {
        if (index < 0 || index >= localPlayerCharacters.Count) return;
        SetActiveCharacter(index);
    }

    /// <summary>
    /// 다음 캐릭터로 순환하며 전환합니다.
    /// </summary>
    public void SwitchToNextCharacter() // [수정] localPlayerCharacters.Count 사용
    {
        int nextIndex = (currentIndex + 1) % localPlayerCharacters.Count;
        SetActiveCharacter(nextIndex);
    }

    private void SetActiveCharacter(int index)
    {
        // 모든 캐릭터 끄고 선택된 캐릭터만 켜기
        for (int i = 0; i < localPlayerCharacters.Count; i++)
        {
            // [수정] SetActive 대신 CharacterController2D 컴포넌트를 활성화/비활성화 합니다.
            var controller = localPlayerCharacters[i].GetComponent<CharacterController2D>();
            if (controller != null)
            {
                controller.enabled = (i == index);
            }

            // 캐릭터 GameObject는 항상 활성화 상태로 유지합니다.
            localPlayerCharacters[i].SetActive(true);
        }

        currentIndex = index;

        // UI 매니저에 현재 캐릭터 연결
        skillUIManager.SetCharacter(localPlayerCharacters[index]);

        // 점프 버튼에 현재 캐릭터의 컨트롤러 연결
        if (jumpButtonTrigger != null)
        {
            var controller = localPlayerCharacters[index].GetComponent<CharacterController2D>();
            jumpButtonTrigger.controller = controller;
        }

        // [추가] 카메라가 현재 활성화된 캐릭터를 따라가도록 설정합니다.
        if (battleCamera != null)
        {
            battleCamera.SetTarget(localPlayerCharacters[index].transform);
        }
    }
}
