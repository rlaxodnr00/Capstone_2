using UnityEngine;
using TMPro;

public class TurnMarkerUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI roundText;  // 라운드 번호: "2"
    [SerializeField] private TextMeshProUGUI valueText;  // 행동 값: "78"

    /// <summary>
    /// 라운드 바를 활성화하고 정보를 표시합니다.
    /// </summary>
    /// <param name="round">현재 라운드 번호</param>
    /// <param name="value">다음 턴까지 남은 행동 값</param>
    public void Activate(int round, float value)
    {
        gameObject.SetActive(true);
        if (roundText != null) roundText.text = $"{round}";
        if (valueText != null) valueText.text = value.ToString("F0");
    }

    /// <summary>
    /// 라운드 바를 비활성화합니다.
    /// </summary>
    public void Deactivate()
    {
        gameObject.SetActive(false);
    }
}
