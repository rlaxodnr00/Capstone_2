using UnityEngine;
using System;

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
            Debug.LogWarning($"AP 부족! 현재: {currentAP}, 필요: {amount}");
            OnInsufficientAP?.Invoke();
            return false;
        }

        currentAP -= amount;
        OnAPChanged?.Invoke(currentAP, maxAP);
        return true;
    }

    /// <summary>
    /// 턴마다 AP를 회복합니다.
    /// </summary>
    public void RegenerateAPPerTurn()
    {
        currentAP = Mathf.Min(currentAP + apRegenPerTurn, maxAP);
        OnAPChanged?.Invoke(currentAP, maxAP);
        Debug.Log($"AP 회복! 현재 AP: {currentAP}");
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
        currentAP = Mathf.Clamp(value, 0, maxAP);
        OnAPChanged?.Invoke(currentAP, maxAP);
    }
}