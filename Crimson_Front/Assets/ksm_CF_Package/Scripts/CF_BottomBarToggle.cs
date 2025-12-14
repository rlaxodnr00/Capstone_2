using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using TMPro;

public class CF_BottomBarToggle : MonoBehaviour
{
    [Header("하단 바 대상")]
    public RectTransform bottomBar;

    [Header("버튼")]
    public Button toggleButton;
    public TextMeshProUGUI text;

    [Header("애니메이션 설정")]
    [Tooltip("하단 버튼/타이머/행동력 숨김: -440, 하단 버튼/타이머 숨김: -340, 하단 버튼 숨김: -280")]
    public float hiddenY = -300f; // 기본 숨김 Y (루트 캔버스 없을 때 폴백)
    public float shownY = 0f;     // 보일 때의 Y 위치
    public float moveSpeed = 500f; // 이동 속도(px/sec)

    private bool isHidden = false;
    private Coroutine moveCoroutine;

    // 화면 기준 계산용
    private Canvas rootCanvas;
    private RectTransform canvasRect;

    void Start()
    {
        if (toggleButton != null)
            toggleButton.onClick.AddListener(ToggleBar);

        rootCanvas = bottomBar.GetComponentInParent<Canvas>();
        if (rootCanvas != null)
            canvasRect = rootCanvas.GetComponent<RectTransform>();
    }

    void ToggleBar()
    {
        if (moveCoroutine != null) StopCoroutine(moveCoroutine);
        moveCoroutine = StartCoroutine(MoveBar(isHidden ? shownY : GetHiddenY()));
        isHidden = !isHidden;

        if (isHidden)
            text.text = "SHOW";
        else
            text.text = "HIDE";
    }

    // 숨김 시 화면(세이프에어리어) 최하단에 버튼 하단을 맞춘다
    float GetHiddenY()
    {
        if (canvasRect == null) return hiddenY;

        var safeArea = Screen.safeArea;
        var cam = rootCanvas.renderMode == RenderMode.ScreenSpaceCamera ? rootCanvas.worldCamera : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            new Vector2(Screen.width * 0.5f, safeArea.yMin),
            cam,
            out var localSafeBottom);

        // anchors 위치와 관계없이 anchor 기준점 보정 후 pivot 높이만큼 올려 바닥을 맞춘다
        var parentRect = bottomBar.parent as RectTransform;
        float anchorRefY = Mathf.Lerp(parentRect.rect.yMin, parentRect.rect.yMax,
                                      (bottomBar.anchorMin.y + bottomBar.anchorMax.y) * 0.5f);
        float pivotOffset = bottomBar.rect.height * bottomBar.pivot.y;

        return localSafeBottom.y - anchorRefY + (pivotOffset * 2);
    }

    IEnumerator MoveBar(float targetY)
    {
        while (Mathf.Abs(bottomBar.anchoredPosition.y - targetY) > 1f)
        {
            float newY = Mathf.MoveTowards(bottomBar.anchoredPosition.y, targetY, moveSpeed * Time.deltaTime);
            bottomBar.anchoredPosition = new Vector2(bottomBar.anchoredPosition.x, newY);
            yield return null;
        }
        bottomBar.anchoredPosition = new Vector2(bottomBar.anchoredPosition.x, targetY);
    }
}
