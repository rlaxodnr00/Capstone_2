using System;
using System.Collections.Generic;

public interface IBattleActor {
    UnityEngine.Vector2 Position { get; }
    void ApplyDamage(DamageProfile damage);
    // TODO: 적중/회피 훅 등 확장 지점
}

public class BattleContext {
    public Func<IEnumerable<IBattleActor>> EnumerateActors; // 런타임 주입
    public Action<HazardEventRuntimeInfo> OnTelegraph;       // 경고 UI 브로드캐스트
    public Action<string, int> OnEnvIcon;                    // (iconId, remainingTurns)
    public Random rng;                                       // ?? ?? RNG(?? ??)
    public int CurrentTurn;
    public bool IsAuthoritative;
    public GlobalWindState? ActiveWind { get; private set; }
    public Action<GlobalWindState?> OnGlobalWindChanged;

    public void SetGlobalWind(GlobalWindState? state) {
        ActiveWind = state;
        OnGlobalWindChanged?.Invoke(state);
    }
}

[Serializable]
public struct HazardEventRuntimeInfo {
    public string eventId;
    public UnityEngine.Vector2 worldPos;
    public float areaRadius;
    public int startTurn;
    public int endTurn;
    public int currentTurn;
    public int remainingTurns => UnityEngine.Mathf.Max(0, endTurn - currentTurn);
}
