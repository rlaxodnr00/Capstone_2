using UnityEngine;
using UnityEngine.UI;

public class CF_AngleGaugeUI : MonoBehaviour
{
    [SerializeField] Slider angleSlider;
    [SerializeField] float minDeg = 5f, maxDeg = 80f;
    [SerializeField] Button btnLeft, btnRight;
    [SerializeField] float stepDeg = 2f;

    [Header("Hold Settings (optional)")]
    [SerializeField] float holdInitialDelay = 0.25f;
    [SerializeField] float holdRepeatInterval = 0.06f;
    [SerializeField] bool holdAccelerate = true;
    [SerializeField] float holdAccelFactor = 0.92f;
    [SerializeField] float holdMinInterval = 0.02f;

    public System.Action<float> onAngleChanged;

    float CurrentDeg
    {
        get => Mathf.Lerp(minDeg, maxDeg, angleSlider.value);
        set => angleSlider.value = Mathf.InverseLerp(minDeg, maxDeg, Mathf.Clamp(value, minDeg, maxDeg));
    }

    void Awake()
    {
        if (angleSlider != null)
        {
            angleSlider.onValueChanged.AddListener(_ => onAngleChanged?.Invoke(CurrentDeg));
            angleSlider.interactable = false;
            var nav = angleSlider.navigation;
            nav.mode = Navigation.Mode.None;
            angleSlider.navigation = nav;
        }

        if (btnLeft != null)
            btnLeft.onClick.AddListener(() => { Step(-stepDeg); });

        if (btnRight != null)
            btnRight.onClick.AddListener(() => { Step(+stepDeg); });

        SetupHold(btnLeft, -stepDeg);
        SetupHold(btnRight, +stepDeg);
    }

    void SetupHold(Button btn, float delta)
    {
        if (btn == null) return;
        var rep = btn.gameObject.GetComponent<CF_HoldRepeat>();
        if (rep == null) rep = btn.gameObject.AddComponent<CF_HoldRepeat>();
        rep.initialDelay = holdInitialDelay;
        rep.repeatInterval = holdRepeatInterval;
        rep.accelerate = holdAccelerate;
        rep.accelFactor = holdAccelFactor;
        rep.minInterval = holdMinInterval;
        rep.onStep = () => { Step(delta); };
    }

    void Step(float deltaDeg)
    {
        CurrentDeg += deltaDeg;
        onAngleChanged?.Invoke(CurrentDeg);
    }

    public void SetControlsEnabled(bool enabled)
    {
        if (angleSlider != null) angleSlider.interactable = false;
        if (btnLeft != null)
        {
            btnLeft.interactable = enabled;
            var rep = btnLeft.gameObject.GetComponent<CF_HoldRepeat>();
            if (rep != null) rep.enabled = enabled;
        }
        if (btnRight != null)
        {
            btnRight.interactable = enabled;
            var rep = btnRight.gameObject.GetComponent<CF_HoldRepeat>();
            if (rep != null) rep.enabled = enabled;
        }
    }

    public float GetAngleDeg() => CurrentDeg;
    public void SetAngle(float deg) => CurrentDeg = deg;
    public void SetRange(float min, float max) { minDeg = min; maxDeg = max; }
    public void SetStep(float step) => stepDeg = step;
}