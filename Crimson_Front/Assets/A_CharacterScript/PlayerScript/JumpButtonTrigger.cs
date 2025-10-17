using UnityEngine;
using UnityEngine.EventSystems;

public class JumpButtonTrigger : MonoBehaviour, IPointerDownHandler
{
    public CharacterController2D controller;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (controller != null)
        {
            controller.JumpButtonDown();
            // 테스트용 로그
            Debug.Log("[JumpButton] Down → JumpButtonDown()");
        }
        else
        {
            Debug.LogWarning("[JumpButton] controller가 연결되지 않았습니다.");
        }
    }
}
