using UnityEngine;
using TMPro;
using System.Collections;

//현재 미사용 수정 안함

/// <summary>
/// "AP 부족"과 같은 피드백 메시지를 화면에 잠시 띄워주는 UI 컨트롤러입니다.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class FeedbackMessageUI : MonoBehaviour
{
    [Header("UI 참조")]
    public TextMeshProUGUI messageText;

    [Header("애니메이션 설정")]
    public float fadeInDuration = 0.2f;
    public float displayDuration = 1.0f;
    public float fadeOutDuration = 0.5f;

    private CanvasGroup canvasGroup;
    private Coroutine messageCoroutine;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (messageText == null)
        {
            messageText = GetComponentInChildren<TextMeshProUGUI>();
        }
        canvasGroup.alpha = 0; // 시작 시 숨김
    }

    /// <summary>
    /// 지정된 메시지를 화면에 표시합니다.
    /// </summary>
    public void ShowMessage(string message)
    {
        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
        }
        messageCoroutine = StartCoroutine(ShowMessageRoutine(message));
    }

    private IEnumerator ShowMessageRoutine(string message)
    {
        messageText.text = message;

        // Fade In
        float timer = 0f;
        while (timer < fadeInDuration)
        {
            canvasGroup.alpha = Mathf.Lerp(0, 1, timer / fadeInDuration);
            timer += Time.deltaTime;
            yield return null;
        }
        canvasGroup.alpha = 1;

        yield return new WaitForSeconds(displayDuration);

        // Fade Out
        timer = 0f;
        while (timer < fadeOutDuration)
        {
            canvasGroup.alpha = Mathf.Lerp(1, 0, timer / fadeOutDuration);
            timer += Time.deltaTime;
            yield return null;
        }
        canvasGroup.alpha = 0;
    }
}