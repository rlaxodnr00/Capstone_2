using UnityEngine;
using UnityEngine.EventSystems;
using System;

// 드래그 가능한 캐릭터 오브젝트
// 길게 누르기 → 드래그 → 배치
public class DraggableCharacter : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("References")]
    public int characterId; // 캐릭터 ID
    public Canvas canvas; // Canvas (드래그 시 필요)
    public RectTransform rectTransform; // RectTransform

    [Header("Drag Settings")]
    public float longPressThreshold = 0.5f; // 길게 누르기 임계값 (초)
    public float dragThreshold = 10f; // 드래그 시작 거리 임계값

    // 상태
    private bool isDragging = false;
    private bool isLongPress = false;
    private float pointerDownTime = 0f;
    private Vector2 pointerDownPosition;

    // 원래 위치 (드래그 취소 시 복원)
    private Vector3 originalPosition;
    private Transform originalParent;
    private int originalSiblingIndex;

    // 현재 할당된 슬롯
    private PlacementSlot currentSlot;

    // 이벤트
    public event Action<DraggableCharacter> OnDragStarted;
    public event Action<DraggableCharacter> OnDragEnded;
    public event Action<DraggableCharacter, PlacementSlot> OnDroppedOnSlot;

    void Awake()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }
    }

    // 포인터 다운 (터치 시작)
    public void OnPointerDown(PointerEventData eventData)
    {
        pointerDownTime = Time.time;
        pointerDownPosition = eventData.position;
        isLongPress = false;

        Debug.Log($"[Drag] 캐릭터 {characterId} 터치 시작");
    }

    // 포인터 업 (터치 종료)
    public void OnPointerUp(PointerEventData eventData)
    {
        // 길게 누르기 체크만 하고 실제 동작은 OnEndDrag에서
        if (!isDragging && Time.time - pointerDownTime >= longPressThreshold)
        {
            isLongPress = true;
        }

        pointerDownTime = 0f;
    }

    // 드래그 시작
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 일정 시간 이상 눌렀거나, 일정 거리 이상 이동했을 때만 드래그 시작
        float pressDuration = Time.time - pointerDownTime;
        float dragDistance = Vector2.Distance(pointerDownPosition, eventData.position);

        if (pressDuration < longPressThreshold && dragDistance < dragThreshold)
        {
            return; // 짧게 누르고 작게 움직이면 무시
        }

        isDragging = true;
        Debug.Log($"[Drag] 캐릭터 {characterId} 드래그 시작");

        // 원래 위치 저장
        originalPosition = rectTransform.anchoredPosition;
        originalParent = rectTransform.parent;
        originalSiblingIndex = rectTransform.GetSiblingIndex();

        // Canvas 최상위로 이동 (다른 UI 위에 표시)
        rectTransform.SetParent(canvas.transform, true);
        rectTransform.SetAsLastSibling();

        // 현재 슬롯에서 제거
        if (currentSlot != null)
        {
            currentSlot.RemoveCharacter();
            currentSlot = null;
        }

        // 이벤트 발생
        OnDragStarted?.Invoke(this);
    }

    // 드래그 중
    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging) return;

        // 터치 위치로 캐릭터 이동
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvas.transform as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out localPoint
        );

        rectTransform.anchoredPosition = localPoint;
    }

    // 드래그 종료
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging) return;

        Debug.Log($"[Drag] 캐릭터 {characterId} 드래그 종료");
        isDragging = false;

        // 이벤트 발생 (Manager가 처리)
        OnDragEnded?.Invoke(this);
    }

    // 슬롯에 배치
    public void PlaceInSlot(PlacementSlot slot)
    {
        if (slot == null) return;

        currentSlot = slot;

        // 슬롯 위치로 이동
        rectTransform.SetParent(slot.transform, false);
        rectTransform.anchoredPosition = Vector2.zero;
        rectTransform.SetAsFirstSibling(); // 슬롯 배경 위에 표시

        Debug.Log($"[Drag] 캐릭터 {characterId}를 슬롯 {slot.slotIndex}에 배치");
    }

    // 원위치로 복귀
    public void ReturnToOriginalPosition()
    {
        if (originalParent != null)
        {
            rectTransform.SetParent(originalParent, false);
            rectTransform.anchoredPosition = originalPosition;
            rectTransform.SetSiblingIndex(originalSiblingIndex);

            Debug.Log($"[Drag] 캐릭터 {characterId} 원위치로 복귀");
        }
    }

    // 현재 슬롯 설정
    public void SetCurrentSlot(PlacementSlot slot)
    {
        currentSlot = slot;
    }

    // 현재 슬롯 가져오기
    public PlacementSlot GetCurrentSlot()
    {
        return currentSlot;
    }
}


