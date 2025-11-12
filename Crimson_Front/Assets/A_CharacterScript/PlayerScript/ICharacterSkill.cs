/// <summary>
/// 모든 조종 캐릭터가 공통으로 구현해야 하는 스킬 인터페이스.
/// - UI는 이 인터페이스만 알고 캐릭터를 제어합니다.
/// </summary>
public interface ICharacterSkill
{
    /// <summary>기본 공격을 즉시 실행합니다.</summary>
    void ExecuteBasicAttack();
    /// <summary>지정된 인덱스의 스킬을 즉시 실행합니다.</summary>
    void ExecuteSkill(int skillIndex);

    /// <summary>스킬 버튼에 표시할 이름들을 반환</summary>
    string[] GetSkillNames();
}
