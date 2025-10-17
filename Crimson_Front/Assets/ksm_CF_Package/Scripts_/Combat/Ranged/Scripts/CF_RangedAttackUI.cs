using UnityEngine;
using UnityEngine.UI;

public class CF_RangedAttackUI : MonoBehaviour
{
    [SerializeField] bool disableIfSkillDriverExists = true;

    [SerializeField] CF_AngleGaugeUI angleUI;
    [SerializeField] CF_DamageGaugeUI damageUI;
    [SerializeField] Button btnAngleConfirm; // "각도 선택" 버튼
    [SerializeField] Button btnDamageStart;  // "대미지 결정" 버튼 (게이지 시작)

    [SerializeField] CF_RangedAttackController controller;

    bool angleLocked;

    void Awake()
    {
        if (disableIfSkillDriverExists && TryGetComponent<CF_RangedSkillDriver>(out _))
        {
            enabled = false;
        }
    }

    void Start()
    {
        if (!enabled) return;

        if (angleUI != null)
            angleUI.onAngleChanged = null;
            angleUI.onAngleChanged += deg =>
            {
                if (!angleLocked)
                {
                    controller?.SetPreviewEnabled(true);
                    controller?.SetAngleDeg(deg);
                }
            };

        if (btnAngleConfirm != null)
        {
            btnAngleConfirm.onClick.RemoveAllListeners(); // 다른 스크립트의 리스너를 모두 제거
            btnAngleConfirm.onClick.AddListener(OnAngleConfirmed);
            btnAngleConfirm.interactable = true;
        }

        if (btnDamageStart != null)
        {
            btnDamageStart.onClick.RemoveAllListeners();
            btnDamageStart.interactable = false;
        }

        // UI 상태 초기화
        angleLocked = false;
        if (angleUI != null) angleUI.SetControlsEnabled(true);
        controller?.SetPreviewEnabled(false);
    }

    void OnDisable()
    {
        if (controller != null)
            controller.SetPreviewEnabled(false);
    }

    void OnAngleConfirmed()
    {
        if (angleLocked) return;
        if (controller == null || damageUI == null)
        {
            Debug.LogWarning("RangedAttackUI is missing controller or damage gauge reference.");
            return;
        }

        angleLocked = true;

        if (angleUI != null)
        {
            angleUI.SetControlsEnabled(false);
            Debug.Log($"Angle confirmed: {angleUI.GetAngleDeg():F2} deg");
        }

        if (btnAngleConfirm != null) btnAngleConfirm.interactable = false;
        if (btnDamageStart != null) btnDamageStart.interactable = true;

        if (btnDamageStart != null)
        {
            btnDamageStart.onClick.RemoveAllListeners(); // 다른 스크립트의 리스너를 확실히 제거
            btnDamageStart.onClick.AddListener(StartDamageGauge); // 이 스크립트의 리스너만 등록
        }
    }

    void StartDamageGauge()
    {
        if (controller == null || damageUI == null)
        {
            Debug.LogWarning("[CF_RangedAttackUI] Controller or DamageUI is not set.");
            return;
        }

        if (damageUI != null)
        {
            damageUI.gameObject.SetActive(true);
        }

        damageUI.StartGauge();
        damageUI.onLocked -= OnDamageLocked;
        damageUI.onLocked += OnDamageLocked;

        if (btnDamageStart != null) btnDamageStart.interactable = false;
    }

    void OnDamageLocked(float mult, string tag)
    {
        damageUI.onLocked -= OnDamageLocked;
        
        controller?.Fire(mult);
        damageUI.Hide();

        angleLocked = false;

        if (angleUI != null) angleUI.SetControlsEnabled(true);
        if (btnAngleConfirm != null) btnAngleConfirm.interactable = true;
        if (btnDamageStart != null) btnDamageStart.interactable = false;
    }
}