using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

/// <summary>
/// CharacterAP와 연동하여 AP 바 UI를 업데이트합니다.
/// </summary>
public class APBar : MonoBehaviour
{
    [Header("UI 참조")]
    public Slider apSlider;
    public TextMeshProUGUI apText;

    private CharacterAP currentCharacterAP;

    /// <summary>
    /// AP를 표시할 대상을 설정합니다.
    /// </summary>
    public void SetTarget(CharacterAP target)
    {
        // 이전 캐릭터의 이벤트 구독 해제
        if (currentCharacterAP != null)
        {
            currentCharacterAP.OnAPChanged -= UpdateAPBar;
        }

        currentCharacterAP = target;





        if (currentCharacterAP != null)
        {
            // 새 캐릭터의 이벤트 구독 및 즉시 업데이트
            currentCharacterAP.OnAPChanged += UpdateAPBar;
            UpdateAPBar(currentCharacterAP.CurrentAP, currentCharacterAP.MaxAP);
        }
        else
        {
            // 대상이 없으면 UI 비활성화
            UpdateAPBar(0, 1);
        }
    }


    private void UpdateAPBar(int current, int max)
    {
        if (apSlider != null)
        {
            apSlider.maxValue = max;
            apSlider.value = current;
        }

        if (apText != null)
        {
            apText.text = $"{current} / {max}";
        }
    }
}