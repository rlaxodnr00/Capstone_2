/*using UnityEngine;
using UnityEngine.EventSystems;

public class CF_Joystick : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform handle;
    public float handleRange = 50f;

    private Vector2 inputVector;

    public void OnDrag(PointerEventData eventData)
    {
        Vector2 pos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            transform as RectTransform,
            eventData.position,
            eventData.pressEventCamera,
            out pos
        );

        pos = Vector2.ClampMagnitude(pos, handleRange);
        handle.anchoredPosition = pos;
        inputVector = pos / handleRange;
    }

    public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

    public void OnPointerUp(PointerEventData eventData)
    {
        handle.anchoredPosition = Vector2.zero;
        inputVector = Vector2.zero;
    }

    public float Horizontal() => inputVector.x;
    public float Vertical() => inputVector.y;
    public Vector2 Direction() => new Vector2(Horizontal(), Vertical());
}
*/

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CF_Joystick : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("필수")]
    public RectTransform handle;          // 핸들 이미지
    public float handleRange = 50f;       // 반경(픽셀)

    [Header("선택(권장)")]
    public RectTransform background;      // 조이스틱 배경(없으면 this RectTransform)
    public Canvas canvas;                 // 상위 Canvas(없으면 자동 탐색)
    public bool isFloating = false;       // 플로팅 조이스틱 (터치 지점으로 배경 이동)
    [Range(0, 1f)] public float deadZone = 0.05f; // 입력 데드존(정규화 값)

    private Vector2 inputVector;          // -1~1
    private int activePointerId = -1;     // 멀티터치에서 내 손가락 추적
    private Camera uiCam;                 // UI 이벤트 카메라
    private Vector2 startBgPos;           // 고정형일 때 초기 위치 저장

    void Awake()
    {
        if (background == null) background = transform as RectTransform;
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (handle == null) Debug.LogError("[CF_Joystick] handle를 연결하세요.");
        
        // UI 카메라 찾기(SS-Overlay면 null이어도 OK)
        var gr = canvas ? canvas.GetComponent<GraphicRaycaster>() : null;
        uiCam = gr ? gr.eventCamera : null;

        startBgPos = background.anchoredPosition;
    }

    float CanvasScaleFactor => canvas ? canvas.scaleFactor : 1f;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != -1) return; // 이미 다른 손가락이 사용 중
        activePointerId = eventData.pointerId;

        if (isFloating)
        {
            // 터치 지점으로 배경 이동
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                background.parent as RectTransform,
                eventData.position,
                uiCam,
                out lp
            );
            background.anchoredPosition = lp;
        }

        OnDrag(eventData); // 즉시 값 갱신
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;

        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            background, // 배경 기준 로컬 좌표
            eventData.position,
            uiCam,
            out localPoint
        );

        // 스케일 보정된 반경
        float radius = handleRange / CanvasScaleFactor;

        // 반경 내로 클램프
        Vector2 clamped = Vector2.ClampMagnitude(localPoint, radius);

        // 핸들 이동
        handle.anchoredPosition = clamped;

        // -1~1 정규화
        Vector2 raw = clamped / radius;

        // 데드존(정규화값 기준)
        if (raw.magnitude < deadZone) raw = Vector2.zero;

        inputVector = raw;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;
        activePointerId = -1;

        handle.anchoredPosition = Vector2.zero;
        inputVector = Vector2.zero;

        if (!isFloating)
        {
            background.anchoredPosition = startBgPos;
        }
        else
        {
            // 필요하면 플로팅에서 손 떼면 숨기기(옵션)
            // var cg = background.GetComponent<CanvasGroup>();
            // if (cg) cg.alpha = 0f;
        }
    }

    // ===== 외부에서 읽는 API =====
    public float Horizontal() => inputVector.x;
    public float Vertical() => inputVector.y;
    public Vector2 Direction() => inputVector;
}
