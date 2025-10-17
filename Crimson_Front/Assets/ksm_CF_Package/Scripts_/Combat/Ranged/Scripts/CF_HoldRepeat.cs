using UnityEngine;
using UnityEngine.EventSystems;
using System;
using System.Collections;

public class CF_HoldRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public Action onStep;

    public float initialDelay = 0.25f;
    public float repeatInterval = 0.06f;
    public bool accelerate = true;
    public float accelFactor = 0.92f;
    public float minInterval = 0.02f;

    Coroutine loop;
    bool isHeld;

    public void OnPointerDown(PointerEventData eventData)
    {
        isHeld = true;
        if (loop == null) loop = StartCoroutine(HoldLoop());
    }

    public void OnPointerUp(PointerEventData eventData) => StopHold();
    public void OnPointerExit(PointerEventData eventData) => StopHold();
    void OnDisable() => StopHold();

    void StopHold()
    {
        isHeld = false;
        if (loop != null)
        {
            StopCoroutine(loop);
            loop = null;
        }
    }

    IEnumerator HoldLoop()
    {
        onStep?.Invoke();
        float wait = Mathf.Max(0f, initialDelay);
        if (wait > 0f) yield return new WaitForSeconds(wait);

        float interval = Mathf.Max(0.001f, repeatInterval);
        while (isHeld)
        {
            onStep?.Invoke();
            if (accelerate)
                interval = Mathf.Max(minInterval, interval * accelFactor);
            yield return new WaitForSeconds(interval);
        }
    }
}