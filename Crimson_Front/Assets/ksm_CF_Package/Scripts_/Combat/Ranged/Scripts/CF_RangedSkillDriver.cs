using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Drives the ranged/melee skill selection flow.
/// Ranged skills require an angle lock before the damage gauge can begin,
/// while melee skills skip the angle phase and go straight into the gauge.
/// </summary>
public class CF_RangedSkillDriver : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] GameObject anglePanel;
    [SerializeField] GameObject damagePanel;
    [SerializeField] Button angleConfirmButton;
    [SerializeField] Button damageStartButton;
    [SerializeField] CF_AngleGaugeUI angleUI;
    [SerializeField] CF_DamageGaugeUI damageUI;
    [SerializeField] CF_RangedAttackController controller;
    [SerializeField] List<CF_SkillButton> skillButtons = new();

    [Header("Defaults")]
    [SerializeField] float defaultAngleDeg = 45f;
    [SerializeField] float minAngleDeg = 5f;
    [SerializeField] float maxAngleDeg = 80f;
    [SerializeField] float stepDeg = 2f;

    CF_SkillButton activeSkillButton;
    bool angleConfirmed;

    void Awake()
    {
        ConfigureAngleButton();
        ConfigureDamageButton();

        if (angleUI != null)
        {
            angleUI.SetRange(minAngleDeg, maxAngleDeg);
            angleUI.SetStep(stepDeg);
            angleUI.SetControlsEnabled(false);
            angleUI.onAngleChanged = null;
            angleUI.onAngleChanged += deg =>
            {
                Debug.Log($"[AngleChanged] confirmed={angleConfirmed}, deg={deg}");
                if (!angleConfirmed)
                {
                    controller?.SetPreviewEnabled(true);
                    controller?.SetAngleDeg(deg);    // 여기서 v0의 근원값인 currentDeg 갱신
                }
            };
        }
    }

    void Start()
    {
        InitializeUiState();
    }

    void InitializeUiState()
    {
        angleConfirmed = false;
        ShowAngleControls(false);
        HideDamageStartButton();
        SetDamageGaugeVisible(false);
        damageUI?.Hide();
        controller?.SetPreviewEnabled(false);
    }

    internal void RegisterSkillButton(CF_SkillButton button)
    {
        if (button == null || skillButtons.Contains(button)) return;
        skillButtons.Add(button);
    }

    internal void UnregisterSkillButton(CF_SkillButton button)
    {
        if (button == null) return;
        skillButtons.Remove(button);
    }

    public void SelectSkill(CF_SkillButton skillButton)
    {
        if (skillButton == null) return;

        bool switchingFromMelee = activeSkillButton != null && !activeSkillButton.isRanged && skillButton.isRanged;

        activeSkillButton = skillButton;
        angleConfirmed = false;

        if (switchingFromMelee)
        {
            SetDamageGaugeVisible(false);
            damageUI?.Hide();
        }

        if (skillButton.isRanged)
            EnterRangedFlow();
        else
            EnterMeleeFlow();
    }

    void EnterRangedFlow()
    {
        angleConfirmed = false;

        // 1. 피해량 관련 UI는 모두 숨깁니다.
        HideDamageStartButton();
        SetDamageGaugeVisible(false);

        // 2. 각도 조절 UI와 각도 결정 버튼을 활성화합니다.
        ShowAngleControls(true);
        if (angleUI != null)
        {
            angleUI.SetControlsEnabled(true);
            angleUI.SetAngle(defaultAngleDeg);
        }
        ShowAngleConfirmButton(true);
    }

    void EnterMeleeFlow()
    {
        // [수정] 각도 조절 관련 UI는 확실히 숨깁니다.
        ShowAngleControls(false);
        controller?.SetPreviewEnabled(false);

        controller?.Preview?.Hide(); // Hide lingering trajectory preview when switching to melee

        // [수정] 피해량 게이지 시작 로직을 OnDamageStartRequested로 통합합니다.
        OnDamageStartRequested();
    }

    void OnAngleConfirmed()
    {
        if (activeSkillButton == null || !activeSkillButton.isRanged || angleConfirmed)
            return;

        angleConfirmed = true;

        // [수정] 각도 관련 UI를 비활성화합니다.
        angleUI?.SetControlsEnabled(false);
        ShowAngleControls(false);
        ShowAngleConfirmButton(false);

        // [수정] 피해량 결정 시작 버튼을 거치지 않고 바로 피해량 게이지를 시작합니다.
        OnDamageStartRequested();
    }

    void OnDamageStartRequested()
    {
        // 원거리 스킬의 경우 각도 확정 후에, 근접 스킬의 경우 즉시 호출됩니다.
        if (activeSkillButton != null && activeSkillButton.isRanged && !angleConfirmed) 
            return;

        // 1. "피해량 결정 시작" 버튼을 숨깁니다. (이제는 안전장치 역할)
        HideDamageStartButton();

        // 2. 다른 스킬 버튼과의 상호작용을 막습니다.
        SetSkillButtonsInteractable(false);

        // 3. 피해량 게이지 UI를 활성화하고 시작합니다.
        SetDamageGaugeVisible(true);
        damageUI?.StartGauge();
        AttachDamageGaugeCallbacks();
    }

    void AttachDamageGaugeCallbacks()
    {
        if (damageUI == null) return;
        damageUI.onLocked -= OnDamageGaugeLocked;
        damageUI.onLocked += OnDamageGaugeLocked;
    }

    void OnDamageGaugeLocked(float mult, string tag)
    {
        // 콜백이 실행되면 즉시 제거하여 중복 호출을 방지합니다.
        if (damageUI != null) damageUI.onLocked -= OnDamageGaugeLocked;

        bool isRangedSkill = activeSkillButton == null || activeSkillButton.isRanged;
        if (isRangedSkill)
        {
            controller?.Fire(mult);
        }

        Debug.Log($"[RangedSkillDriver] Attack executed ({(isRangedSkill ? "Ranged" : "Melee")}, tag={tag}, mult={mult:F2})");

        ExitSkillFlow();
    }

    void ConfigureAngleButton()
    {
        if (angleConfirmButton == null) return;
        angleConfirmButton.onClick.RemoveAllListeners();
        angleConfirmButton.onClick.AddListener(OnAngleConfirmed);
        angleConfirmButton.interactable = false;
        angleConfirmButton.gameObject.SetActive(false);
    }

    void ConfigureDamageButton()
    {
        if (damageStartButton == null) return;
        damageStartButton.onClick.RemoveAllListeners();
        damageStartButton.onClick.AddListener(OnDamageStartRequested);
        // 초기에는 비활성화 상태로 시작
        damageStartButton.interactable = false;
        damageStartButton.gameObject.SetActive(false);
    }

    void ShowAngleControls(bool visible)
    {
        if (anglePanel != null)
            anglePanel.SetActive(visible);
        else if (angleUI != null)
            angleUI.gameObject.SetActive(visible);

        // 각도 조절 UI가 꺼질 때는 컨트롤도 항상 비활성화합니다.
        if (!visible)
            angleUI?.SetControlsEnabled(false);
    }

    void ShowAngleConfirmButton(bool visible)
    {
        if (angleConfirmButton != null)
        {
            angleConfirmButton.gameObject.SetActive(visible);
            angleConfirmButton.interactable = visible;
        }
    }

    void SetDamageGaugeVisible(bool visible)
    {
        if (damagePanel != null)
            damagePanel.SetActive(visible);
        else if (damageUI != null)
            damageUI.gameObject.SetActive(visible);

        if (!visible && damageUI != null)
        {
            damageUI.onLocked -= OnDamageGaugeLocked;
            damageUI.Hide();
        }
    }

    void ShowDamageStartButton(bool enableInteraction)
    {
        if (damageStartButton == null) return;
        damageStartButton.gameObject.SetActive(true);
        damageStartButton.interactable = enableInteraction;
    }

    void HideDamageStartButton()
    {
        if (damageStartButton == null) return;
        damageStartButton.interactable = false;
        damageStartButton.gameObject.SetActive(false);
    }

    void SetSkillButtonsInteractable(bool enabled)
    {
        for (int i = skillButtons.Count - 1; i >= 0; i--)
        {
            var button = skillButtons[i];
            if (button == null)
            {
                skillButtons.RemoveAt(i);
                continue;
            }
            button.SetInteractable(enabled);
        }
    }

    /// <summary>
    /// Called externally when the attack flow finishes and UI should be reset.
    /// </summary>
    public void ExitSkillFlow()
    {
        ShowAngleControls(false);
        HideDamageStartButton();
        SetDamageGaugeVisible(false);
        controller?.Preview?.Hide();
        controller?.SetPreviewEnabled(false);
        damageUI?.Hide();

        // [수정] 모든 UI 버튼의 GameObject를 비활성화하여 확실하게 숨깁니다.
        angleConfirmButton?.gameObject.SetActive(false);
        damageStartButton?.gameObject.SetActive(false);

        activeSkillButton = null;
        angleConfirmed = false;
        SetSkillButtonsInteractable(true);
    }
}
