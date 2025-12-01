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
    private List<GameObject> localPlayerCharacters = new List<GameObject>(); // 외부에서 직접 접근하지 않도록 private으로 변경

    [Header("UI 매니저 참조")]
    public SkillUIManager skillUIManager;
    public JumpButtonTrigger jumpButtonTrigger; // 점프 버튼 참조 (자동으로 찾음)    

    private int currentIndex = 0;
    private GameObject activeCharacter = null; // 현재 활성화된 캐릭터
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

        // Initialize 시점에는 어떤 캐릭터도 활성화하지 않고, TurnManager의 OnTurnStarted 이벤트를 기다립니다.
        // 모든 캐릭터의 컨트롤러를 비활성화 상태로 시작합니다.
        foreach (GameObject character in localPlayerCharacters)
        {
            var controller = character.GetComponent<CharacterController2D>();
            if (controller != null)
            {
                controller.enabled = false;
            }
            character.SetActive(true); // GameObject 자체는 활성화 유지
        }

        Debug.Log($"[CharacterManager] {localPlayerCharacters.Count}개의 캐릭터로 초기화 완료. 턴 시작 대기 중.");
    }

    /// <summary>
    /// TurnManager에 의해 호출되어 현재 턴의 캐릭터를 활성화합니다.
    /// 로컬 플레이어의 캐릭터만 활성화하며, 상대방 캐릭터는 조용히 무시합니다.
    /// </summary>
    /// <param name="characterToActivate">현재 턴의 캐릭터 GameObject (null일 경우 모든 캐릭터 비활성화)</param>
    public void SetActiveTurnCharacter(GameObject characterToActivate)
    {
        if (characterToActivate == null)
        {
            SetActiveCharacter(-1); // 모든 캐릭터 비활성화
            return;
        }

        int newIndex = localPlayerCharacters.IndexOf(characterToActivate);
        if (newIndex == -1)
        {
            // 상대방 캐릭터이거나 로컬 플레이어 캐릭터 목록에 없는 경우
            // 조용히 모든 캐릭터를 비활성화 (상대방 턴이므로 정상 동작)
            SetActiveCharacter(-1);
            return;
        }

        // 로컬 플레이어의 캐릭터인 경우 활성화
        SetActiveCharacter(newIndex);
        Debug.Log($"[CharacterManager] 턴 캐릭터 활성화: {characterToActivate.name}");
    }

    /// <summary>
    /// 현재 활성화된 캐릭터를 반환합니다.
    /// </summary>
    public GameObject GetActiveCharacter() // public 유지
    {
        return activeCharacter;
    }

    private void SetActiveCharacter(int index)
    {
        // 모든 캐릭터 끄고 선택된 캐릭터만 켜기
        for (int i = 0; i < localPlayerCharacters.Count; i++)
        {   
            // [수정] SetActive 대신 CharacterController2D 컴포넌트를 활성화/비활성화 합니다.
            bool activate = (i == index);
            var controller = localPlayerCharacters[i].GetComponent<CharacterController2D>();
            if (controller != null)
            {
                controller.enabled = activate;
            }

            // [수정] 캐릭터가 죽은 상태가 아닐 경우에만 활성화합니다.
            // 이렇게 하면 사망한 캐릭터가 턴 변경 시 다시 살아나지 않습니다.
            var health = localPlayerCharacters[i].GetComponent<CharacterHealth>();
            if (health != null && health.IsDead())
            {
                // 이미 죽은 캐릭터는 활성화하지 않고 건너뜁니다.
            }
            else {
                localPlayerCharacters[i].SetActive(true);
            }
            if (activate) // 활성화되는 캐릭터만 activeCharacter로 설정
            {
                activeCharacter = localPlayerCharacters[i];
            }
        }

        currentIndex = index;

        // UI 매니저에 현재 캐릭터 연결
        // [수정] SkillUIManager의 APBar는 BattleManager에서 직접 현재 턴 캐릭터의 AP를 바인딩하도록 변경
        // CharacterManager는 로컬 플레이어의 캐릭터가 활성화될 때만 SkillUIManager에 캐릭터를 설정합니다.
        if(skillUIManager != null && activeCharacter != null) // activeCharacter는 현재 활성화된 로컬 캐릭터
        {
            skillUIManager.SetCharacter(activeCharacter);
        }

        // 점프 버튼에 현재 캐릭터의 컨트롤러 연결

        if (jumpButtonTrigger != null)
        {   
            if (index >= 0 && index < localPlayerCharacters.Count)
            {
                var controller = localPlayerCharacters[index].GetComponent<CharacterController2D>();
                jumpButtonTrigger.controller = controller;
            }
            else
            {
                jumpButtonTrigger.controller = null; // 내 턴이 아니면 점프 버튼 컨트롤러 연결 해제
            }
        }
    }
}
