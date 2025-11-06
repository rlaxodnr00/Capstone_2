using UnityEngine;
using UnityEngine.UI;

public class CharacterHPBar : MonoBehaviour
{
    [Header("Refs")]
    public CharacterHealth target;   // ← 타입을 CharacterHealth로!
    public Image fill;               // Fill 이미지 (Type=Filled, Method=Horizontal)
    public CanvasGroup cg;           // 선택: 가득 차면 숨기기
    public Transform billboardTarget; // 선택: 바라볼 카메라(비우면 main)

    [Header("Options")]
    public bool faceCamera = true;
    public bool hideWhenFull = true;
    [Range(0f, 1f)] public float smooth = 0.2f; // 0=즉시, 0.2~0.4 추천

    [Header("Colors")]
    public Gradient gradient;        // 0=red ~ 1=green

    private float targetFill = 1f;

    private void Awake()
    {
        if (!target) target = GetComponentInParent<CharacterHealth>();
        if (!cg) cg = GetComponent<CanvasGroup>();
        if (!fill) Debug.LogError("[CharacterHPBar] Fill Image 연결 필요");

        if (target != null)
        {
            // 구독
            target.OnHealthChanged += OnHealthChanged;
            // 초기값 반영
            OnHealthChanged(0, target.CurrentHP, target.maxHP);
        }
    }

    private void OnDestroy()
    {
        if (target != null)
            target.OnHealthChanged -= OnHealthChanged;
    }

    private void LateUpdate()
    {
        // 부드러운 보간
        float t = 1f - Mathf.Pow(1f - 0.999f, Time.deltaTime / Mathf.Max(0.0001f, smooth));
        fill.fillAmount = Mathf.Lerp(fill.fillAmount, targetFill, t);

        // 색상 그라데이션
        if (gradient != null)
            //fill.color = gradient.Evaluate(fill.fillAmount);

        // 카메라 바라보기(월드 스페이스 캔버스용)
        if (faceCamera)
        {
            Transform cam = billboardTarget ? billboardTarget : (Camera.main ? Camera.main.transform : null);
            if (cam)
            {
                // 완전 정면 빌보드
                transform.forward = cam.forward;
            }
        }
    }

    private void OnHealthChanged(int damageTaken, int cur, int max)
    {
        targetFill = (max <= 0) ? 0f : (cur / (float)max);

        if (cg && hideWhenFull)
            cg.alpha = (targetFill >= 0.999f) ? 0f : 1f;
    }

    // (호환 유지) 기존 CharacterHealth에서 직접 호출하던 경우 지원
    public void UpdateHP(int cur, int max)
    {
        OnHealthChanged(0, cur, max);
        // 즉시 반영 원하면 아래 한 줄 추가:
        // fill.fillAmount = targetFill;
    }
}
