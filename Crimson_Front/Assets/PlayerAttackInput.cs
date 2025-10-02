// PlayerAttackInput.cs
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Animator))]
public class PlayerAttackInput : MonoBehaviour
{
    Animator anim;

    void Awake() => anim = GetComponent<Animator>();

    void Update()
    {
        // UI 위 클릭이면 입력 무시
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        // 좌클릭 또는 Q키로 캐스팅 시작
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Q))
        {
            anim.ResetTrigger("Attack");   // 혹시 남아 있으면 정리
            anim.SetTrigger("Casting");    // ← 이제 캐스팅 상태로 진입
        }
    }
}
