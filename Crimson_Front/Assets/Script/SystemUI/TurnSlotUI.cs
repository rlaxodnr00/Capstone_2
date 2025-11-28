using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

public class TurnSlotUI : MonoBehaviour
{
    [Header("Common")]
    [SerializeField] private GameObject characterVisuals; // 캐릭터용 UI 묶음

    [Header("Character UI")]
    [SerializeField] private Image iconImage;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private TextMeshProUGUI actionValueText;

    [Header("Default Assets")]
    [SerializeField] private Color defaultColor = Color.gray;

    public void Clear()
    {
        gameObject.SetActive(false);
    }

    // 캐릭터 표시
    public void SetCharacter(int viewID, float actionValue, Color teamColor)
    {
        gameObject.SetActive(true);

        if (characterVisuals != null)
        {
            characterVisuals.SetActive(true);
        }

        if (backgroundImage != null)
        {
            backgroundImage.color = teamColor;
        }

        if (actionValueText != null)
        {
            actionValueText.text = actionValue.ToString("F0");
        }

        PhotonView view = PhotonView.Find(viewID);
        if (view != null && iconImage != null)
        {
            var renderer = view.GetComponentInChildren<SpriteRenderer>();
            if (renderer != null) iconImage.sprite = renderer.sprite;
        }
    }

    // 이벤트 표시
    public void SetEvent(string eventID, float actionValue, Sprite eventIcon)
    {
        gameObject.SetActive(true);

        if (characterVisuals != null)
        {
            characterVisuals.SetActive(true);
        }

        if (backgroundImage != null)
        {
            backgroundImage.color = Color.yellow;
        }

        if (iconImage != null)
        {
            iconImage.sprite = eventIcon;
        }

        if (actionValueText != null)
        {
            actionValueText.text = actionValue.ToString("F0");
        }
    }
}