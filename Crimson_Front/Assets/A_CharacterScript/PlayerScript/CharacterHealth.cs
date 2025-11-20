using UnityEngine;
using System;
using System.Collections;
using Photon.Pun;

/// <summary>
/// 캐릭터의 체력(HP)을 관리하는 컴포넌트입니다.
/// 데미지 적용, 회복, 사망 처리 및 관련 이벤트를 담당합니다.
/// </summary>
public class CharacterHealth : MonoBehaviour, IBattleActor
{
    [Header("체력 설정")]
    public int maxHP = 100;
    [SerializeField] private int currentHP;

    [Header("상태")]
    [Tooltip("현재 적용 중인 피해 감소율 (0.0 = 0%, 1.0 = 100%)")]
    [SerializeField] private float damageReductionFactor = 0f;
    private Coroutine damageReductionCoroutine;
    private PhotonView photonView;

    // --- 이벤트 ---
    /// <summary>
    /// 체력이 변경될 때 호출되는 이벤트입니다. (입은 데미지, 현재 HP, 최대 HP)
    /// UI(HP바) 업데이트에 사용됩니다.
    /// </summary>
    public event Action<int, int, int> OnHealthChanged;

    /// <summary>
    /// 체력이 0 이하가 되어 사망했을 때 호출되는 이벤트입니다.
    /// </summary>
    public event Action OnDied;

    // --- 프로퍼티 ---
    /// <summary>
    /// 현재 체력을 반환합니다.
    /// </summary>
    public int CurrentHP => currentHP;

    public Vector2 Position => transform.position;

    /// <summary>
    /// 캐릭터가 사망했는지 여부를 반환합니다.
    /// </summary>
    public bool IsDead() => currentHP <= 0;

    private void Awake()
    {
        // 시작 시 체력을 최대로 설정합니다.
        photonView = GetComponent<PhotonView>() ?? GetComponentInParent<PhotonView>();
        currentHP = maxHP;
    }

    private void Start()
    {
        // UI 등이 초기 체력 값을 알 수 있도록 이벤트를 한번 호출합니다.
        OnHealthChanged?.Invoke(0, currentHP, maxHP);
    }

    /// <summary>
    /// 캐릭터에게 데미지를 적용합니다. 피해량 감소 효과가 반영됩니다.
    /// </summary>
    /// <param name="damage">적용할 기본 데미지 양</param>
    public void ApplyDamage(int damage)
    {
        ApplyDamageInternal(damage, true);
    }

    public void ApplyDamage(DamageProfile damageProfile)
    {
        ApplyDamageInternal(damageProfile.amount, true);
    }

    public void ApplyDamageNetworked(int damage)
    {
        ApplyDamageInternal(damage, true);
    }

    public void ApplyDamageNetworked(DamageProfile damageProfile)
    {
        ApplyDamageInternal(damageProfile.amount, true);
    }

    public void ApplyDamageLocalOnly(int damage)
    {
        ApplyDamageInternal(damage, false);
    }


    /// <summary>
    /// 캐릭터의 체력을 회복시킵니다.
    /// </summary>
    /// <param name="amount">회복할 체력 양</param>
    public void Heal(int amount)
    {
        if (IsDead()) return;

        currentHP = Mathf.Clamp(currentHP + Mathf.Abs(amount), 0, maxHP);
        OnHealthChanged?.Invoke(0, currentHP, maxHP);
    }
    
    /// <summary>
    /// 지정된 시간 동안 피해 감소 효과를 적용합니다. (예: 방어 스킬)
    /// </summary>
    /// <param name="reductionFactor">피해 감소율 (0.5 = 50% 감소)</param>
    /// <param name="duration">지속 시간 (초)</param>
    public void ApplyDamageReduction(float reductionFactor, float duration)
    {
        if (damageReductionCoroutine != null) StopCoroutine(damageReductionCoroutine);
        damageReductionCoroutine = StartCoroutine(DamageReductionRoutine(reductionFactor, duration));
    }

    private IEnumerator DamageReductionRoutine(float factor, float duration)
    {
        damageReductionFactor = Mathf.Clamp01(factor);
        Debug.Log($"피해 감소 {factor * 100}% 효과가 {duration}초 동안 활성화됩니다.");
        yield return new WaitForSeconds(duration);
        damageReductionFactor = 0f;
        Debug.Log("피해 감소 효과가 종료되었습니다.");
    }
    private void ApplyDamageInternal(int damage, bool tryNetworkSync)
    {
        if (IsDead())
            return;

        if (tryNetworkSync && TryBroadcastDamage(damage))
            return;

        ApplyDamageLocal(damage);
    }

    private bool TryBroadcastDamage(int damage)
    {
        if (photonView == null || !PhotonNetwork.InRoom)
            return false;

        photonView.RPC(nameof(RPC_CF_ApplyDamage), RpcTarget.All, damage);
        return true;
    }

    [PunRPC]
    private void RPC_CF_ApplyDamage(int damage)
    {
        ApplyDamageLocal(damage);
    }

    private void ApplyDamageLocal(int damage)
    {
        int finalDamage = Mathf.RoundToInt(Mathf.Abs(damage) * (1 - damageReductionFactor));
        currentHP = Mathf.Clamp(currentHP - finalDamage, 0, maxHP);
        OnHealthChanged?.Invoke(finalDamage, currentHP, maxHP);

        if (currentHP <= 0)
            OnDied?.Invoke();
    }

}
