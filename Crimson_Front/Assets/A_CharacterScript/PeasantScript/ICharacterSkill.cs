/// <summary>
/// 모든 조종 캐릭터가 공통으로 구현해야 하는 스킬 인터페이스.
/// - UI는 이 인터페이스만 알고 캐릭터를 제어합니다.
/// </summary>
public interface ICharacterSkill
{
    /// <summary>스킬 선택/취소 토글 (같은 index 한 번 더 누르면 취소)</summary>
    void ToggleBasicAttack();

    void ToggleSkill(int skillIndex);
    
    /// <summary>애니메이션 중간 시점 등 실제 시전/발사 시 호출</summary>
    void OnSkillShoot();

    /// <summary>스킬 버튼에 표시할 이름들을 반환</summary>
    string[] GetSkillNames();
}
