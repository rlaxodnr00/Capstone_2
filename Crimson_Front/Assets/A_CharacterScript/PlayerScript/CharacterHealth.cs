using UnityEngine;

public class CharacterHealth : MonoBehaviour
{
    [Header("체력 설정")]
    public int maxHP = 100;
    private int currentHP;

    private CharacterHPBar hpBar;

    void Start()
    {
        currentHP = maxHP;
        hpBar = GetComponentInChildren<CharacterHPBar>();
        hpBar.UpdateHP(currentHP, maxHP);
    }

    public void ApplyDamage(int damage)
    {
        currentHP -= damage;
        if (currentHP < 0) currentHP = 0;

        hpBar.UpdateHP(currentHP, maxHP);
    }

    public bool IsDead()
    {
        return currentHP <= 0;
    }
}
