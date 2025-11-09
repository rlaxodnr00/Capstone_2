// PlayerAttackInput.cs
using UnityEngine;
using UnityEngine.EventSystems;
using Photon.Pun;

[RequireComponent(typeof(Animator))]
public class PlayerAttackInput : MonoBehaviour
{
    Animator anim;
    private PhotonView pv;

    void Awake()
    {
        anim = GetComponent<Animator>();
        pv = GetComponent<PhotonView>();
    }

    void Update()
    {
        // 자신의 캐릭터가 아니면 무시
        if (pv != null && !pv.IsMine) return;

        // UI 위 클릭이면 입력 무시
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        // [문제 2 해결] 자신의 턴일 때만 공격 가능
        if (NetworkTestTurnManager.Instance != null && !NetworkTestTurnManager.Instance.IsMyTurn())
            return;

        // 좌클릭 또는 Q키로 캐스팅 시작
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Q))
        {
            anim.ResetTrigger("Attack");   // 혹시 남아 있으면 정리
            anim.SetTrigger("Casting");    // ← 이제 캐스팅 상태로 진입
        }
    }
}
