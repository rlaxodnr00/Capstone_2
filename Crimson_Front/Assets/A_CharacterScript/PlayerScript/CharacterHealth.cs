using UnityEngine;
using System;

public class CharacterHealth : MonoBehaviour
{
    [Header("체력 설정")]
    public int maxHP = 100;
    [SerializeField] private int currentHP;

    // HP 변경 브로드캐스트(HP바가 구독)
    public event Action<int, int> OnHealthChanged;
    public event Action OnDied;

    // 필요시 외부 조회용
    public int CurrentHP => currentHP;
    public bool IsDead() => currentHP <= 0;

    private void Awake()
    {
        currentHP = maxHP;
    }

    private void Start()
    {
        // 시작 시 현재값 알림(HP바 초기화)
        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    public void ApplyDamage(int damage)
    {
        if (IsDead()) return;

        currentHP = Mathf.Clamp(currentHP - Mathf.Abs(damage), 0, maxHP);
        OnHealthChanged?.Invoke(currentHP, maxHP);
        if (currentHP <= 0) OnDied?.Invoke();
    }

    public void Heal(int amount)
    {
        if (IsDead()) return;

        currentHP = Mathf.Clamp(currentHP + Mathf.Abs(amount), 0, maxHP);
        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    // (호환 유지) 기존 코드에서 직접 호출하던 경우를 대비
    public void ForceSetHP(int cur, int max)
    {
        maxHP = Mathf.Max(1, max);
        currentHP = Mathf.Clamp(cur, 0, maxHP);
        OnHealthChanged?.Invoke(currentHP, maxHP);
    }
}
