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

        // 캐릭터 아이콘 설정
        if (iconImage != null)
        {
            PhotonView view = PhotonView.Find(viewID);
            if (view != null)
            {
                var renderer = view.GetComponentInChildren<SpriteRenderer>();
                if (renderer != null && renderer.sprite != null)
                {
                    iconImage.sprite = renderer.sprite;
                    iconImage.color = Color.white; // 정상 표시
                }
                else
                {
                    // 캐릭터를 찾았지만 스프라이트가 없는 경우
                    iconImage.sprite = null;
                    iconImage.color = new Color(1, 1, 1, 0.5f); // 반투명 처리
                    Debug.LogWarning($"[TurnSlotUI] ViewID {viewID}의 캐릭터 스프라이트를 찾을 수 없습니다.");
                }
            }
            else
            {
                // 캐릭터를 찾지 못한 경우 (사망했거나 제거됨)
                iconImage.sprite = null;
                iconImage.color = new Color(1, 1, 1, 0.5f); // 반투명 처리
                Debug.LogWarning($"[TurnSlotUI] ViewID {viewID}의 PhotonView를 찾을 수 없습니다.");
            }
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
            // 이벤트 아이콘이 null이면 기본 이미지로 설정하거나 숨김
            if (eventIcon != null)
            {
                iconImage.sprite = eventIcon;
                iconImage.color = Color.white; // 정상 표시
            }
            else
            {
                // 이벤트 아이콘이 없으면 아이콘을 숨기거나 기본 스프라이트로 설정
                iconImage.sprite = null;
                iconImage.color = new Color(1, 1, 1, 0); // 투명하게 처리
                Debug.LogWarning($"[TurnSlotUI] 이벤트 아이콘을 찾을 수 없습니다: eventID={eventID}");
            }
        }

        if (actionValueText != null)
        {
            actionValueText.text = actionValue.ToString("F0");
        }
    }
}