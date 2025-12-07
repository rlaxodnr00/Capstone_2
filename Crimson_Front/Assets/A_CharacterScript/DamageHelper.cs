using UnityEngine;
using Photon.Pun;

public static class DamageHelper
{
    public static void ApplyDamage(GameObject target, int amount)
    {
        if (target == null) return;

        var pv = target.GetComponent<PhotonView>();
        if (pv != null && pv.Owner != null && pv.ViewID > 0)
        {
            // 대상에 NetworkDamageReceiver가 붙어있는지 확인 (rpc 대상 존재 확인)
            var receiver = pv.GetComponent<NetworkDamageReceiver>();
            if (receiver != null)
            {
                pv.RPC(nameof(NetworkDamageReceiver.RPC_ReceiveDamage), pv.Owner, amount);
                return;
            }
            else
            {
                // receiver가 없으면 안전하게 로컬 SendMessage(호환 모드)
                Debug.LogWarning($"[DamageHelper] NetworkDamageReceiver 없음. 로컬 SendMessage로 적용: {target.name}");
                target.SendMessage("TakeDamage", amount, SendMessageOptions.DontRequireReceiver);
                return;
            }
        }

        // fallback: 로컬에서 직접 호출
        target.SendMessage("TakeDamage", amount, SendMessageOptions.DontRequireReceiver);
    }
}