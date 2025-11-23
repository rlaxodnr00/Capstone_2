// PlayerAttackInput.cs
using UnityEngine;
using UnityEngine.EventSystems;
using Photon.Pun;
using System;

[RequireComponent(typeof(Animator))]
public class PlayerAttackInput : MonoBehaviour
{
    Animator anim;
    private PhotonView pv;

    void Start()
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

    }

    public void OnEndTurnButton()
    {
        TurnManager.Instance.RequestEndTurn();
    }

}
