using UnityEngine;
using UnityEngine.UI;

// 캐릭터 배치 슬롯
// 상태에 따라 색상 변경: 비어있음(하얀색), 할당됨(초록색), 배치 가능(노란색)
public class PlacementSlot : MonoBehaviour
{
    [Header("Settings")]
    public int slotIndex; // 슬롯 인덱스 (0~4)

    [Header("Visual")]
    public Image backgroundImage; // 배경 이미지 (색상 변경용)

    [Header("Colors")]
    public Color emptyColor = Color.white;      // 비어있음
    public Color occupiedColor = Color.green;   // 할당됨
    public Color hoverColor = Color.yellow;     // 배치 가능 (호버)

    // 상태
    public enum SlotState
    {
        Empty,      // 비어있음
        Occupied,   // 캐릭터 할당됨
        Hover       // 배치 가능 (드래그 중)
    }

    private SlotState currentState = SlotState.Empty;
    private DraggableCharacter assignedCharacter; // 현재 배치된 캐릭터

    void Awake()
    {
        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }

        // 초기 상태: 비어있음
        SetState(SlotState.Empty);
    }

    // 상태 설정
    public void SetState(SlotState newState)
    {
        currentState = newState;

        if (backgroundImage != null)
        {
            switch (currentState)
            {
                case SlotState.Empty:
                    backgroundImage.color = emptyColor;
                    break;
                case SlotState.Occupied:
                    backgroundImage.color = occupiedColor;
                    break;
                case SlotState.Hover:
                    backgroundImage.color = hoverColor;
                    break;
            }
        }

        Debug.Log($"[Slot] 슬롯 {slotIndex} 상태 변경: {newState}");
    }

    // 캐릭터 배치
    public void AssignCharacter(DraggableCharacter character)
    {
        if (character == null) return;

        assignedCharacter = character;
        character.PlaceInSlot(this);
        character.SetCurrentSlot(this);

        SetState(SlotState.Occupied);

        Debug.Log($"[Slot] 슬롯 {slotIndex}에 캐릭터 {character.characterId} 할당");
    }

    // 캐릭터 제거
    public void RemoveCharacter()
    {
        if (assignedCharacter != null)
        {
            Debug.Log($"[Slot] 슬롯 {slotIndex}에서 캐릭터 {assignedCharacter.characterId} 제거");
            assignedCharacter = null;
        }

        SetState(SlotState.Empty);
    }

    // 현재 캐릭터 가져오기
    public DraggableCharacter GetCharacter()
    {
        return assignedCharacter;
    }

    // 비어있는지 확인
    public bool IsEmpty()
    {
        return assignedCharacter == null;
    }

    // 호버 상태 표시
    public void ShowHover()
    {
        if (currentState != SlotState.Occupied)
        {
            SetState(SlotState.Hover);
        }
    }

    // 호버 상태 해제
    public void HideHover()
    {
        if (currentState == SlotState.Hover)
        {
            SetState(SlotState.Empty);
        }
    }

    // 캐릭터 교환
    public DraggableCharacter SwapCharacter(DraggableCharacter newCharacter)
    {
        DraggableCharacter oldCharacter = assignedCharacter;

        // 기존 캐릭터 제거
        RemoveCharacter();

        // 새 캐릭터 배치
        AssignCharacter(newCharacter);

        Debug.Log($"[Slot] 슬롯 {slotIndex}에서 캐릭터 교환: {oldCharacter?.characterId} → {newCharacter.characterId}");

        return oldCharacter;
    }
}


