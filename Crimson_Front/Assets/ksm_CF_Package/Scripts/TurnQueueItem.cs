using UnityEngine;
using UnityEngine.UI;


    public class TurnQueueItem : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private Image portrait;
        [SerializeField] private Image highlightRing;   // optional
        [SerializeField] private CanvasGroup canvasGroup;

        // 데이터
        public string Id { get; private set; }
        public int Speed { get; private set; } // 비교용 메타

        // 내부 상태
        bool isCurrent = false;

        public void Bind(string id, int speed, Sprite sprite)
        {
            Id = id;
            Speed = speed;
            if (portrait) portrait.sprite = sprite;
            SetCurrent(false, instant:true);
        }

        public void SetPortrait(Sprite sprite)
        {
            if (portrait) portrait.sprite = sprite;
        }

        public void SetCurrent(bool value, bool instant = false)
        {
            isCurrent = value;

            if (highlightRing) highlightRing.enabled = value;
            if (canvasGroup)
            {
                if (instant)
                {
                    canvasGroup.alpha = value ? 1f : 0.75f;
                    transform.localScale = value ? Vector3.one * 1.08f : Vector3.one;
                }
                else
                {
                    // 가벼운 트윈
                    StopAllCoroutines();
                    StartCoroutine(FadeTo(value ? 1f : 0.75f, value ? 1.08f : 1f, 0.12f));
                }
            }
        }

        System.Collections.IEnumerator FadeTo(float targetAlpha, float targetScale, float dur)
        {
            float t = 0f;
            float a0 = canvasGroup.alpha;
            float s0 = transform.localScale.x;

            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / dur);
                canvasGroup.alpha = Mathf.Lerp(a0, targetAlpha, k);
                float s = Mathf.Lerp(s0, targetScale, k);
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            canvasGroup.alpha = targetAlpha;
            transform.localScale = new Vector3(targetScale, targetScale, 1f);
        }
    }

