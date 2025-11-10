using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CF_BattleBars : MonoBehaviour
{
    public Image apFill, timerFill;
    public TextMeshProUGUI apText, timerText;

    public void SetAP(float cur, float max)
    {
        apFill.fillAmount = cur / max;
        apText.text = $"행동력 {Mathf.RoundToInt(cur)} / {Mathf.RoundToInt(max)}";
    }
    
    public void SetTimer(float remain, float max)
    {
        timerFill.fillAmount = remain / max;
        timerText.text = $"타이머 {Mathf.CeilToInt(remain)}";
    }
}

