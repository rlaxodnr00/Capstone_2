using Photon.Pun;
using UnityEngine;

/// <summary>
/// Photon으로 생성된 플레이어 오브젝트의 레이어(팀)를 안정적으로 설정합니다.
/// - 소유자(pv.IsMine)가 팀을 결정하고 RPC로 모든 클라이언트에 동기화합니다.
/// - InstantiationData가 있으면 우선 사용합니다.
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class PlayerSetup : MonoBehaviour, IPunInstantiateMagicCallback
{
    [Header("Layer names (exact match with Project Settings > Tags and Layers)")]
    [SerializeField] private string redTeamLayerName = "RedTeam";
    [SerializeField] private string blueTeamLayerName = "BlueTeam";

    private PhotonView pv;
    private bool applied;

    private void Awake()
    {
        pv = GetComponent<PhotonView>();
    }

    // OnPhotonInstantiate는 모든 클라이언트에서 호출되므로, 실제 레이어 결정을 소유자만 수행하도록 함.
    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        UnityEngine.Debug.Log($"[PlayerSetup] OnPhotonInstantiate '{gameObject.name}' Owner:{pv?.Owner?.ActorNumber.ToString() ?? "null"} IsMine:{pv?.IsMine} InstData:{FormatInst(pv?.InstantiationData)}");

        // 소유자만 레이어를 결정하고 RPC로 전파
        if (!pv.IsMine)
        {
            UnityEngine.Debug.Log($"[PlayerSetup] Not owner, skipping decision for '{gameObject.name}'.");
            return;
        }

        object[] inst = pv.InstantiationData;
        int layerToApply = -1;

        if (inst != null && inst.Length > 0)
        {
            if (inst[0] is int teamId)
            {
                string layerName = teamId == 0 ? redTeamLayerName : blueTeamLayerName;
                layerToApply = LayerMask.NameToLayer(layerName);
                UnityEngine.Debug.Log($"[PlayerSetup] Owner decided teamId={teamId}, layerName={layerName} -> layerIndex={layerToApply}");
            }
            else if (inst[0] is string layerNameStr)
            {
                layerToApply = LayerMask.NameToLayer(layerNameStr);
                UnityEngine.Debug.Log($"[PlayerSetup] Owner received layerName='{layerNameStr}' -> layerIndex={layerToApply}");
            }
        }

        if (layerToApply < 0)
        {
            // InstData가 없거나 잘못된 경우 ActorNumber 기반 폴백으로 결정
            if (pv.Owner != null)
            {
                int teamId = (pv.Owner.ActorNumber % 2 == 1) ? 0 : 1;
                string layerName = teamId == 0 ? redTeamLayerName : blueTeamLayerName;
                layerToApply = LayerMask.NameToLayer(layerName);
                UnityEngine.Debug.Log($"[PlayerSetup] Owner fallback teamId={teamId}, layerName={layerName} -> layerIndex={layerToApply}");
            }
            else
            {
                UnityEngine.Debug.LogWarning($"[PlayerSetup] Owner null and no InstData on '{gameObject.name}' - cannot decide layer.");
                return;
            }
        }

        if (layerToApply < 0)
        {
            UnityEngine.Debug.LogError($"[PlayerSetup] Computed invalid layer index ({layerToApply}) for '{gameObject.name}'. Check Project Settings > Tags and Layers.");
            return;
        }

        // 모든 클라이언트에 동기화된 적용 (버퍼 사용으로 뒤에 들어오는 클라이언트도 동일하게 받음)
        pv.RPC(nameof(SyncLayerRPC), RpcTarget.AllBuffered, layerToApply);
    }

    private void Start()
    {
        // 만약 RPC가 이미 적용되어 있으면 Start에서 아무 것도 하지 않음
        UnityEngine.Debug.Log($"[PlayerSetup] Start '{gameObject.name}' applied={applied} Owner:{pv?.Owner?.ActorNumber.ToString() ?? "null"}");
    }

    [PunRPC]
    private void SyncLayerRPC(int layer)
    {
        if (applied)
        {
            UnityEngine.Debug.Log($"[PlayerSetup] SyncLayerRPC: already applied on '{gameObject.name}'.");
            return;
        }

        if (layer < 0)
        {
            UnityEngine.Debug.LogError($"[PlayerSetup] SyncLayerRPC received invalid layer {layer} for '{gameObject.name}'");
            return;
        }

        SetLayerRecursively(gameObject, layer);
        applied = true;
        UnityEngine.Debug.Log($"[PlayerSetup] SyncLayerRPC applied layerIndex={layer} to '{gameObject.name}'");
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

    private static string FormatInst(object[] inst)
    {
        if (inst == null) return "null";
        try { return string.Join(", ", System.Array.ConvertAll(inst, o => o?.ToString() ?? "null")); }
        catch { return "unprintable"; }
    }
}