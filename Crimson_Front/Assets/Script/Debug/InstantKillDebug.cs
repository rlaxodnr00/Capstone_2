using UnityEngine;

/// <summary>
/// 테스트용 디버그 유틸: 내 턴일 때 현재 턴 캐릭터를 즉사시킵니다.
/// 씬에 빈 오브젝트를 만들고 이 스크립트를 붙인 뒤, 버튼 OnClick에 KillCurrentTurnCharacter를 연결하면 됩니다.
/// 기존 코드를 건드리지 않으므로 테스트 후 삭제/비활성화만 하면 됩니다.
/// </summary>
public class InstantKillDebug : MonoBehaviour
{
    /// <summary>
    /// 매개변수 없는 버튼용 훅.
    /// 자신의 턴이 아니면 무시하고, 현재 턴 캐릭터의 CharacterHealth에 큰 피해를 줍니다.
    /// </summary>
    public void KillCurrentTurnCharacter()
    {
        var turnManager = TurnManager.Instance;
        if (turnManager == null) return;
        if (!turnManager.IsLocalPlayersTurn()) return;

        var view = turnManager.GetCurrentTurnView();
        if (view == null) return;

        var health = view.GetComponent<CharacterHealth>();
        if (health == null) return;

        // 매우 큰 피해를 줘서 즉사시키기
        const int lethalDamage = 999999;
        health.ApplyDamage(lethalDamage);
    }
}
