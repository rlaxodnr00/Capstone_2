using Photon.Pun;
using UnityEngine;

public class PlayerSetup : MonoBehaviour
{
    private PhotonView pv;

    void Start()
    {
        pv = GetComponent<PhotonView>();

        // 이 스크립트가 붙어있는 게임오브젝트가 내 플레이어일 경우에만 실행
        if (pv.IsMine)
        {
            // ActorNumber는 1부터 시작합니다.
            if (PhotonNetwork.LocalPlayer.ActorNumber == 1)
            {
                // 첫 번째 플레이어는 "RedTeam" 레이어로 설정
                SetLayerRecursively(gameObject, LayerMask.NameToLayer("RedTeam"));
                Debug.Log("This is Player 1, setting layer to RedTeam.");
            }
            else
            {
                // 그 외 플레이어는 "BlueTeam" 레이어로 설정
                SetLayerRecursively(gameObject, LayerMask.NameToLayer("BlueTeam"));
                Debug.Log($"This is Player {PhotonNetwork.LocalPlayer.ActorNumber}, setting layer to BlueTeam.");
            }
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