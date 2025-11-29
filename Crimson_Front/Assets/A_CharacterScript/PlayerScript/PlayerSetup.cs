using Photon.Pun;
using UnityEngine;

// 현재 미사용
public class PlayerSetup : MonoBehaviour
{
    private PhotonView pv;

    void Start()
    {
        pv = GetComponent<PhotonView>();

        // 이 스크립트가 붙어있는 게임오브젝트의 PhotonView 소유자(Owner)의 ActorNumber를 기반으로 레이어를 설정합니다.
        // 이 로직은 모든 클라이언트에서 모든 플레이어 오브젝트에 대해 실행되어야 합니다.
        if (pv.Owner.ActorNumber == 1)
        {
            // 첫 번째 플레이어(ActorNumber 1)는 "RedTeam" 레이어로 설정
            SetLayerRecursively(gameObject, LayerMask.NameToLayer("BlueTeam"));
            Debug.Log($"Player {pv.Owner.ActorNumber} (Owner of this PhotonView) is set to BlueTeam.");
        }
        else
        {
            // 그 외 플레이어는 "BlueTeam" 레이어로 설정
            SetLayerRecursively(gameObject, LayerMask.NameToLayer("RedTeam"));
            Debug.Log($"Player {pv.Owner.ActorNumber} (Owner of this PhotonView) is set to RedTeam.");
        }
    }
    /// <summary>
    /// 지정된 게임오브젝트와 모든 자식 오브젝트의 레이어를 재귀적으로 변경합니다.
    /// </summary>
    void SetLayerRecursively(GameObject obj, int newLayer)
    {
        if (obj == null) return;

        obj.layer = newLayer;

        foreach (Transform child in obj.transform)
        {
            if (child == null) continue;
            SetLayerRecursively(child.gameObject, newLayer);
        }
    }
}