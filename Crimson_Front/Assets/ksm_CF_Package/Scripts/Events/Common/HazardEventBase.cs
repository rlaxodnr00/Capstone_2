using UnityEngine;

public abstract class HazardEventBase : MonoBehaviour, ICombatEvent {
    public string Id => _def != null ? _def.eventId : GetType().Name;

    protected HazardEventDef _def;
    protected BattleContext _ctx;
    protected int _endTurn;
    protected bool _active;

    protected static CharacterHealth TryGetHealth(IBattleActor actor)
    {
        if (actor is Component comp && comp.TryGetComponent(out CharacterHealth health))
            return health;

        // Actor가 직접 Component가 아니라면 부모/자식에서 찾아도 됨
        return null;
    }

    protected static CharacterHealth[] FindAllHealthTargets()
    {
        return FindObjectsByType<CharacterHealth>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    }



    public virtual void Arm(HazardEventDef def, BattleContext ctx) {
        _def = def; _ctx = ctx; _active = true;
        _endTurn = def.startTurn + Mathf.Max(0, def.durationTurns);
        BroadcastTelegraph();
        if (_def.icon != null) _ctx?.OnEnvIcon?.Invoke(_def.eventId, _endTurn - _ctx.CurrentTurn);
    }

    public virtual void Tick(int currentTurn) {
        if (!_active) return;
        _ctx.CurrentTurn = currentTurn;
        if (_def.icon != null) _ctx?.OnEnvIcon?.Invoke(_def.eventId, Mathf.Max(0, _endTurn - currentTurn));
    }

    public virtual void Disarm() {
        _active = false;
        Destroy(gameObject);
    }

    protected void BroadcastTelegraph() {
        var info = new HazardEventRuntimeInfo {
            eventId = Id,
            worldPos = _def.worldPos,
            areaRadius = _def.areaRadius,
            startTurn = _def.startTurn,
            endTurn = _endTurn,
            currentTurn = _ctx?.CurrentTurn ?? 0
        };
        _ctx?.OnTelegraph?.Invoke(info);
    }

    protected bool IsActorInRadius(IBattleActor a) {
        if (_def.areaRadius <= 0f) return Vector2.Distance(a.Position, _def.worldPos) < 0.25f;
        return Vector2.Distance(a.Position, _def.worldPos) <= _def.areaRadius;
    }
}

// 프리팹이 없다면 기본으로 붙는 무동작 이벤트(카운트/텔레그래프만)
public class NoOpEvent : HazardEventBase { }
