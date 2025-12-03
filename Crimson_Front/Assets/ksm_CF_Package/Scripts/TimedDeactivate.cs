using System.Collections;
using UnityEngine;

/// <summary>
/// OnEnable 시점부터 지정 시간 후 스스로 비활성화합니다.
/// Restart(duration)으로 재시작할 수 있습니다.
/// </summary>
public class TimedDeactivate : MonoBehaviour
{
    [Tooltip("활성화 이후 유지 시간(초).")]
    public float lifetime = 1.2f;

    Coroutine routine;

    void OnEnable()
    {
        Restart(lifetime);
    }

    public void Restart(float duration)
    {
        lifetime = duration;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Co_DeactivateAfter(duration));
    }

    IEnumerator Co_DeactivateAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, seconds));
        gameObject.SetActive(false);
        routine = null;
    }
}
