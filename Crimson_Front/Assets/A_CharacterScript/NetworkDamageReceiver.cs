using UnityEngine;
using Photon.Pun;

[RequireComponent(typeof(PhotonView))]
public class NetworkDamageReceiver : MonoBehaviourPun
{
    [PunRPC]
    public void RPC_ReceiveDamage(int amount)
    {
        Debug.Log($"[NetworkDamageReceiver] RPC_ReceiveDamage ¹ÞÀ½: {amount} on {gameObject.name}");
        gameObject.SendMessage("TakeDamage", amount, SendMessageOptions.DontRequireReceiver);
    }
}