using UnityEngine;
using UnityEngine.EventSystems;

// 미사용 수정 안함

/// <summary>
/// UI 요소를 마우스로 드래그하여 Z축을 기준으로 회전시키는 스크립트.
/// RectTransform이 있는 UI GameObject에 추가하여 사용합니다.
/// </summary>
public class UIDragRotator : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    [Header("회전 설정")]
    [Tooltip("회전시킬 대상 RectTransform. 비워두면 이 컴포넌트가 붙은 오브젝트를 사용합니다.")]
    public RectTransform target;

    [Tooltip("회전 감도. 값이 클수록 조금만 움직여도 많이 회전합니다.")]
    public float sensitivity = 1.0f;

    [Tooltip("회전 각도를 제한합니다.")]
    public bool clampAngle = true;

    [Tooltip("최소 회전 각도 (Z축)")]
    [Range(0, 360)]
    public float minAngle = 10f;

    [Tooltip("최대 회전 각도 (Z축)")]
    [Range(0, 360)]
    public float maxAngle = 70f;

    private Vector2 lastDragPosition;

    void Awake()
    {
        if (target == null)
        {
            target = GetComponent<RectTransform>();
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // 드래그 시작 시점의 마우스 위치 저장
        RectTransformUtility.ScreenPointToLocalPointInRectangle(target, eventData.position, eventData.pressEventCamera, out lastDragPosition);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (target == null) return;

        // 현재 마우스 위치 계산
        RectTransformUtility.ScreenPointToLocalPointInRectangle(target, eventData.position, eventData.pressEventCamera, out Vector2 currentDragPosition);

        // X축 이동량을 회전량으로 변환
        float angleDelta = (currentDragPosition.x - lastDragPosition.x) * sensitivity;

        // 현재 각도에 변화량 적용
        float newAngle = target.localEulerAngles.z - angleDelta;

        // 각도 제한 (0~360도 범위 유지 및 최소/최대 클램핑)
        newAngle = (newAngle + 360) % 360;
        if (clampAngle)
        {
            newAngle = Mathf.Clamp(newAngle, minAngle, maxAngle);
        }

        target.localRotation = Quaternion.Euler(0, 0, newAngle);

        // 다음 프레임을 위해 현재 위치를 마지막 위치로 저장
        lastDragPosition = currentDragPosition;
    }
}