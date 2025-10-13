using UnityEngine;
using UnityEngine.UI;

public class CharacterHPBar : MonoBehaviour
{
    public Slider hpSlider;
    public Vector3 offset = new Vector3(0, 1.5f, 0); // 머리 위 위치

    private Transform target;

    void Start()
    {
        target = transform.parent; // 캐릭터 기준
    }

    void LateUpdate()
    {
        // 캐릭터 머리 위 고정
        transform.position = Camera.main.WorldToScreenPoint(target.position + offset);
    }

    public void UpdateHP(int current, int max)
    {
        hpSlider.value = (float)current / max;
    }
}
