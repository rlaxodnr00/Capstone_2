using UnityEngine;

/// <summary>
/// 캐릭터의 기본 능력치(HP, 공격력, 방어력, 속도 등)를 정의합니다.
/// 현재는 TurnManager에서 속도(speed)만 사용합니다.
/// </summary>
public class CharacterBaseInfo : MonoBehaviour
{
    [Header("기본 능력치")]
    [Tooltip("캐릭터의 최대 체력")]
    public int maxHP = 100;

    [Tooltip("캐릭터의 기본 공격력")]
    public int attack = 10;

    [Tooltip("캐릭터의 기본 방어력")]
    public int defense = 0;

    [Header("턴 속도")]
    [Tooltip("턴 순서를 결정하는 속도 값 (높을수록 먼저 행동)")]
    public float speed = 10f;
}














