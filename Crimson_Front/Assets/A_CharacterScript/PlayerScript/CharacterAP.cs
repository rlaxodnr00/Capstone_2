using UnityEngine;
using System;
using Photon.Pun;

/// <summary>
/// 캐릭터의 행동력(AP)을 관리합니다.
/// </summary>
public class CharacterAP : MonoBehaviour
{
    [Header("행동력(AP) 설정")]
    [SerializeField] private int maxAP = 1000;
    [SerializeField] private int currentAP;
    [Tooltip("턴마다 회복되는 AP 양")]
    public int basicAttackAPCost = 10; // [추가] 기본 공격 AP 소모량
    public int apRegenPerTurn = 100;

    private PhotonView photonView;

    /// <summary>
    /// AP가 변경될 때 호출됩니다. (현재 AP, 최대 AP)
    /// </summary>
    public event Action<int, int> OnAPChanged;

    /// <summary>
    /// AP가 부족할 때 호출됩니다.
    /// </summary>
    public event Action OnInsufficientAP;

    /// <summary>
    /// 현재 AP를 반환합니다.
    /// </summary>
    public int CurrentAP => currentAP;

    /// <summary>
    /// 최대 AP를 반환합니다.
    /// </summary>
    public int MaxAP => maxAP;
    private void Awake()
    {
        photonView = GetComponent<PhotonView>() ?? GetComponentInParent<PhotonView>();
        currentAP = maxAP;
    }

    private void Start()
    {
        // UI 초기화를 위해 시작 시 이벤트 호출
        OnAPChanged?.Invoke(currentAP, maxAP);
    }

    /// <summary>
    /// 지정된 양의 AP를 소모합니다.
    /// </summary>
    /// <returns>소모에 성공하면 true를 반환합니다.</returns>
    public bool ConsumeAP(int amount)
    {
        if (currentAP < amount)
        {
            Debug.LogWarning($"[CharacterAP] Not enough AP (current: {currentAP}, required: {amount})");
            OnInsufficientAP?.Invoke();
            return false;
        }

        UpdateAP(currentAP - amount, true);
        return true;
    }

    /// <summary>
    /// 턴마다 AP를 회복합니다.
    /// </summary>
    public void RegenerateAPPerTurn()
    {
        UpdateAP(currentAP + apRegenPerTurn, true);
        Debug.Log($"[CharacterAP] Regenerated. Current AP: {currentAP}");
    }

    /// <summary>
    /// 지정된 양의 AP가 있는지 확인합니다.
    /// </summary>
    public bool HasEnoughAP(int amount)
    {
        return currentAP >= amount;
    }

    /// <summary>
    /// AP를 특정 값으로 강제 설정합니다 (디버그 또는 특수 상황용).
    /// </summary>
    public void SetAP(int value)
    {
        UpdateAP(value, true);
    }

    private void UpdateAP(int desiredValue, bool notifyListeners)
    {
        currentAP = Mathf.Clamp(desiredValue, 0, maxAP);
        if (notifyListeners)
        {
            OnAPChanged?.Invoke(currentAP, maxAP);
        }

        BroadcastAPSync();
    }

    private void BroadcastAPSync()
    {
        if (photonView == null || !PhotonNetwork.InRoom)
            return;

        if (!(photonView.IsMine || PhotonNetwork.IsMasterClient))
            return;

        photonView.RPC(nameof(RPC_CF_SyncAP), RpcTarget.Others, currentAP);
    }

    [PunRPC]
    private void RPC_CF_SyncAP(int syncedValue)
    {
        currentAP = Mathf.Clamp(syncedValue, 0, maxAP);
        OnAPChanged?.Invoke(currentAP, maxAP);
    }
}
