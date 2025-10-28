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
    public float hiddenY = -300f; // 완전히 숨겨질 Y 위치
    public float shownY = 0f;     // 보일 때의 Y 위치
    public float moveSpeed = 500f; // 이동 속도(px/sec)

    private bool isHidden = false;
    private Coroutine moveCoroutine;

    void Start()
    {
        if (toggleButton != null)
            toggleButton.onClick.AddListener(ToggleBar);
    }

    void ToggleBar()
    {
        if (moveCoroutine != null) StopCoroutine(moveCoroutine);
        moveCoroutine = StartCoroutine(MoveBar(isHidden ? shownY : hiddenY));
        isHidden = !isHidden;
        if (isHidden)
        {
            text.text = "보이기";
        }
        else
        {
            text.text = "숨기기";
        }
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
