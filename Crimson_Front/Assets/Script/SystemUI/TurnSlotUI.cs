using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Photon.Pun;

public class TurnSlotUI : MonoBehaviour
{
    [Header("Components")]
    [SerializeField] private Image iconImage;       // ĳ����/�̺�Ʈ ������
    [SerializeField] private Image backgroundImage; // �� ����/���
    [SerializeField] private TextMeshProUGUI actionValueText; // ���� �ൿ ��ġ (����)

    [Header("Default Assets")]
    [SerializeField] private Sprite roundMarkerIcon; // 30���� ��Ŀ�� ������ (��� ��)
    [SerializeField] private Color defaultColor = Color.gray; // �⺻ ����

    public void Clear()
    {
        gameObject.SetActive(false);
    }

    // ĳ���� ǥ��
    public void SetCharacter(int viewID, float actionValue, Color teamColor)
    {
        gameObject.SetActive(true);
        backgroundImage.color = teamColor;
        actionValueText.text = actionValue.ToString("F0"); // �Ҽ��� ����

        PhotonView view = PhotonView.Find(viewID);
        if (view != null)
        {
            // ����: ĳ���Ϳ� �ִ� SpriteRenderer�� ���� ������Ʈ���� ������ ��������
            // ������Ʈ ������ �°� ���� �ʿ� (���⼭�� �̸����� ��ü�ϰų� �ӽ� ����)
            var renderer = view.GetComponentInChildren<SpriteRenderer>();
            if (renderer != null) iconImage.sprite = renderer.sprite;
        }
    }

    // ���� ��Ŀ ǥ�� (30 Turn)
    public void SetRoundMarker(float actionValue)
    {
        gameObject.SetActive(true);
        backgroundImage.color = defaultColor; // ȸ�� �� �߸���
        iconImage.sprite = roundMarkerIcon;   // �𷡽ð質 ��� ������
        actionValueText.text = actionValue.ToString("F0");
    }

    // �̺�Ʈ ǥ�� (���� ��)
    public void SetEvent(string eventID, float actionValue, Sprite eventIcon)
    {
        gameObject.SetActive(true);
        backgroundImage.color = Color.yellow; // �����
        iconImage.sprite = eventIcon;
        actionValueText.text = actionValue.ToString("F0");
    }
}