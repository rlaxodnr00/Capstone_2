using UnityEngine;
using System;
using Photon.Pun;

/// <summary>
/// 캐릭터의 행동력(AP)을 관리합니다.
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class CharacterAP : MonoBehaviour, IPunObservable
{
    [Header("행동력(AP) 설정")]    
    [SerializeField] private int maxAP = 1000;
    [SerializeField] private int currentAP;
    [Tooltip("턴마다 회복되는 AP 양")]
    public int basicAttackAPCost = 10; // [추가] 기본 공격 AP 소모량
    public int apRegenPerTurn = 100;

    private PhotonView pv;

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
        pv = GetComponent<PhotonView>();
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
        // AP 소모는 내 캐릭터에서만 실행되어야 합니다.
        if (!pv.IsMine) return false;

        if (currentAP < amount)
        {
            Debug.LogWarning($"AP 부족! 현재: {currentAP}, 필요: {amount}");
            OnInsufficientAP?.Invoke();
            return false;
        }
        
        // 로컬에서 AP를 먼저 변경하고, 변경된 값을 모든 클라이언트에 RPC로 알립니다.
        int newAP = currentAP - amount;
        pv.RPC(nameof(SyncAP), RpcTarget.All, newAP);

        return true;
    }

    




    /// <summary>
    /// 턴마다 AP를 회복합니다.
    /// </summary>
    public void RegenerateAPPerTurn()
    {
        // AP 회복은 내 캐릭터에서만 실행되어야 합니다.
        if (!pv.IsMine) return;

        int newAP = Mathf.Min(currentAP + apRegenPerTurn, maxAP);
        pv.RPC(nameof(SyncAP), RpcTarget.All, newAP);
        Debug.Log($"AP 회복 시도! 새로운 AP: {newAP}");
    }

    [PunRPC]
    private void SyncAP(int newAP)
    {
        // 모든 클라이언트가 이 RPC를 받아서 AP를 업데이트하고 UI 이벤트를 발생시킵니다.
        currentAP = newAP;
        OnAPChanged?.Invoke(currentAP, maxAP);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // 이 인터페이스는 IPunObservable을 위해 필요하지만, RPC를 사용하므로 내용은 비워둡니다.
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
        // 이 함수는 주로 디버그용이므로 마스터 클라이언트만 실행하도록 제한하는 것이 좋습니다.
        if (!PhotonNetwork.IsMasterClient) return;

        int newAP = Mathf.Clamp(value, 0, maxAP);
        pv.RPC(nameof(SyncAP), RpcTarget.All, newAP);
    }
}