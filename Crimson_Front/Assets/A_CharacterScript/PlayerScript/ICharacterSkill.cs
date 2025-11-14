using UnityEngine;

/// <summary>
/// 모든 조종 캐릭터가 공통으로 구현해야 하는 스킬 인터페이스.
/// - UI는 이 인터페이스만 알고 캐릭터를 제어합니다.
/// </summary>
public interface ICharacterSkill
{
    /// <summary>UI 흐름 없이 기본 공격을 즉시 실행합니다. (주로 디버그 또는 AI용)</summary>
    void ExecuteBasicAttack();
    /// <summary>UI 흐름 없이 지정된 인덱스의 스킬을 즉시 실행합니다.</summary>
    void ExecuteSkill(int skillIndex);

    /// <summary>AttackFlowManager가 전달한 값으로 기본 공격을 실행합니다.</summary>
    void ExecuteBasicAttack(float angle, float power);
    /// <summary>AttackFlowManager가 전달한 값으로 스킬을 실행합니다.</summary>
    void ExecuteSkill(int skillIndex, float angle, float power);

    /// <summary>스킬 버튼에 표시할 이름들을 반환</summary>
    string[] GetSkillNames();

    /// <summary>기본 공격 아이콘을 반환합니다.</summary>
    Sprite GetBasicAttackIcon();

    /// <summary>스킬 버튼에 표시할 아이콘들을 반환합니다.</summary>
    Sprite[] GetSkillIcons();

    /// <summary>애니메이션 이벤트에서 호출될 실제 발사 함수입니다.</summary>
    void FireProjectileNow();

    /// <summary>현재 선택된 공격/스킬이 원거리인지 여부를 반환합니다.</summary>
    bool IsRangedAttack(bool isSkill, int skillIndex);

    /// <summary>지정된 인덱스의 스킬에 필요한 AP 소모량을 반환합니다.</summary>
    int GetSkillAPCost(int skillIndex);

    /// <summary>기본 공격의 AP 소모량을 반환합니다.</summary>
    int GetBasicAttackAPCost();
}
