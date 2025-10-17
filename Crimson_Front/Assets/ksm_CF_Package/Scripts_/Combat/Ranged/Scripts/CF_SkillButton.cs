using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 간단 스킬용 스킬 버튼.
/// 버튼을 누르면 Driver.SelectSkill(this)을 호출합니다.
/// </summary>
[RequireComponent(typeof(Button))]
public class CF_SkillButton : MonoBehaviour
{
    public CF_RangedSkillDriver driver;
    public bool isRanged = true;

    Button cachedButton;

    void Awake()
    {
        cachedButton = GetComponent<Button>();
        cachedButton.onClick.AddListener(OnClicked);

        if (driver == null)
            Debug.LogWarning($"{nameof(CF_SkillButton)} on {name} has no driver assigned.");
        else
            driver.RegisterSkillButton(this);
    }

    void OnEnable()
    {
        if (driver != null)
            driver.RegisterSkillButton(this);
    }

    void OnDisable()
    {
        if (driver != null)
            driver.UnregisterSkillButton(this);
    }

    void OnDestroy()
    {
        if (driver != null)
            driver.UnregisterSkillButton(this);
    }

    void OnClicked()
    {
        if (!cachedButton.interactable) return;
        driver?.SelectSkill(this);
    }

    public void SetInteractable(bool enabled)
    {
        if (cachedButton == null)
            cachedButton = GetComponent<Button>();
        if (cachedButton != null)
            cachedButton.interactable = enabled;
    }
}