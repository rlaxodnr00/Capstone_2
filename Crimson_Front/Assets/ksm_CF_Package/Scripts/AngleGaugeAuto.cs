using UnityEngine;
using UnityEngine.Events;

public class AngleGaugeAuto : MonoBehaviour
{
    [Header("Target to rotate (this RectTransform)")]
    public RectTransform gauge;              // 회전시킬 RectTransform (보통 자기 자신)

    [Header("Angle range (deg)")]
    [Tooltip("최소/최대 각도(도). Pivot=(0,0) 기준, Z+는 반시계(CCW).")]
    public float minAngle = 0f;             // 예: 10°
    public float maxAngle = 90f;             // 예: 80°

    [Header("Motion")]
    [Tooltip("1초에 몇 도 움직일지(절대 속도)")]
    public float speedDegPerSec = 90f;       // 1초에 90도 이동
    [Tooltip("양 끝에서 왕복(Ping-Pong)")]
    public bool pingPong = true;
    [Tooltip("시작 시 자동 재생")]
    public bool playOnEnable = true;
    [Tooltip("시간 스케일 무시(일시정지 중에도 움직임)")]
    public bool useUnscaledTime = false;

    [Header("Easing (0..1 보간에 적용)")]
    public AnimationCurve easing = AnimationCurve.Linear(0,0, 1,1);

    [Header("Direction")]
    [Tooltip("시계방향으로 증가하도록 뒤집기(스프라이트 방향이 반대일 때 체크)")]
    public bool clockwisePositive = false;

    [Header("Events")]
    public UnityEvent<float> onAngleChanged; // 현재 각도(도) 브로드캐스트

    float curAngle;   // 현재 각도(도)
    int dir = 1;      // 진행 방향 +1/-1
    bool playing;

    void Reset()
    {
        gauge = transform as RectTransform;
    }

    void OnEnable()
    {
        playing = playOnEnable;
        // 시작 각도는 min으로 고정
        curAngle = Mathf.Clamp(curAngle == 0 ? minAngle : curAngle, Mathf.Min(minAngle,maxAngle), Mathf.Max(minAngle,maxAngle));
        ApplyRotation();
    }

    void Update()
    {
        if (!playing || gauge == null) return;

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        if (pingPong)
        {
            // 왕복 이동: curAngle을 min↔max 사이에서 반사(reflect)
            curAngle += dir * speedDegPerSec * dt;

            if (curAngle >= maxAngle) { curAngle = maxAngle; dir = -1; }
            else if (curAngle <= minAngle) { curAngle = minAngle; dir = +1; }
        }
        else
        {
            // 한 방향으로만 이동, 끝에서 멈춤
            curAngle = Mathf.MoveTowards(curAngle, maxAngle, speedDegPerSec * dt);
        }

        ApplyRotation();
    }

    void ApplyRotation()
    {
        // 0..1 정규화 → 이징 적용(원하는 경우)
        float t = Mathf.InverseLerp(minAngle, maxAngle, curAngle);
        float eased = easing.Evaluate(t);
        float easedAngle = Mathf.Lerp(minAngle, maxAngle, eased);

        // 시계/반시계 뒤집기 옵션
        float z = clockwisePositive ? -easedAngle : easedAngle;

        gauge.localRotation = Quaternion.Euler(0, 0, z);
        onAngleChanged?.Invoke(GetCurrentAngleDeg());
    }

    /// <summary>현재 각도(도)를 반환(항상 0~360 범위가 아님. 설정 범위 내 값).</summary>
    public float GetCurrentAngleDeg() => curAngle;

    /// <summary>재생/정지 제어</summary>
    public void Play()  => playing = true;
    public void Pause() => playing = false;

    /// <summary>즉시 특정 각도로 이동</summary>
    public void JumpTo(float angleDeg)
    {
        curAngle = Mathf.Clamp(angleDeg, Mathf.Min(minAngle,maxAngle), Mathf.Max(minAngle,maxAngle));
        ApplyRotation();
    }

    /// <summary>범위를 런타임에 교체</summary>
    public void SetRange(float minDeg, float maxDeg, bool keepRatio = true)
    {
        float oldMin = minAngle, oldMax = maxAngle;
        float ratio = Mathf.InverseLerp(oldMin, oldMax, curAngle);

        minAngle = minDeg; maxAngle = maxDeg;

        if (keepRatio)
            curAngle = Mathf.Lerp(minAngle, maxAngle, ratio);
        else
            curAngle = Mathf.Clamp(curAngle, Mathf.Min(minAngle,maxAngle), Mathf.Max(minAngle,maxAngle));

        ApplyRotation();
    }
}
