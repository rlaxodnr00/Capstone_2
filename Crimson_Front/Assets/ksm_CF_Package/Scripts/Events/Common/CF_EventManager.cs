using System;
using System.Collections.Generic;
using UnityEngine;

public class CF_EventManager : MonoBehaviour {
    public static CF_EventManager Instance { get; private set; }

    [Header("Debug")]
    public bool autoWireUI = true;

    private readonly List<(HazardEventDef def, ICombatEvent handler)> _active = new();
    private readonly List<HazardEventDef> _scheduled = new();

    private BattleContext _ctx;

    public event Action<HazardEventRuntimeInfo> OnEventTelegraph;

    private void Awake() {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _ctx = new BattleContext {
            EnumerateActors = DefaultEnumerateActors,
            OnEnvIcon = (id, remain) => CF_EnvUI.UpdateIcon(id, remain),
            rng = new System.Random(12345),
            CurrentTurn = 0,
            IsAuthoritative = true
        };
        _ctx.OnTelegraph += RaiseTelegraph;
    }

    public void InjectContext(BattleContext ctx) {
        if (ctx == null) throw new ArgumentNullException(nameof(ctx));
        _ctx = ctx;
        _ctx.OnTelegraph += RaiseTelegraph;
        if (_ctx.OnEnvIcon == null) {
            _ctx.OnEnvIcon = (id, remain) => CF_EnvUI.UpdateIcon(id, remain);
        }
    }

    public int CurrentTurn => _ctx != null ? _ctx.CurrentTurn : 0;

    public void Schedule(HazardEventDef def) {
        if (def == null) return;
        _scheduled.Add(def);
    }

    public void Cancel(string eventId) {
        for (int i = _active.Count - 1; i >= 0; --i) {
            if (_active[i].def.eventId == eventId) {
                _active[i].handler.Disarm();
                _active.RemoveAt(i);
            }
        }

        for (int i = _scheduled.Count - 1; i >= 0; --i) {
            if (_scheduled[i].eventId == eventId) {
                _scheduled.RemoveAt(i);
            }
        }
    }

    public bool IsScheduled(string eventId) {
        foreach (var def in _scheduled) if (def.eventId == eventId) return true;
        return false;
    }

    public bool IsActive(string eventId) {
        foreach (var a in _active) if (a.def.eventId == eventId) return true;
        return false;
    }

    public bool HasActiveEvents => _active.Count > 0;

    public bool HasActiveOrPendingEventForTurn(int turnIndex) {
        if (turnIndex <= 0) {
            return HasActiveEvents || _scheduled.Count > 0;
        }

        foreach (var active in _active) {
            var def = active.def;
            if (def == null) continue;

            int startTurn = def.startTurn;
            int duration = Mathf.Max(1, def.durationTurns);
            int endTurn = startTurn + duration;

            if (turnIndex >= startTurn && turnIndex < endTurn) {
                return true;
            }
        }

        foreach (var def in _scheduled) {
            if (def == null) continue;
            if (def.startTurn <= turnIndex) {
                return true;
            }
        }

        return false;
    }

    public void OnTurnStart(int turnIndex) {
        if (_ctx == null) return;
        _ctx.CurrentTurn = turnIndex;

        for (int i = _scheduled.Count - 1; i >= 0; --i) {
            var def = _scheduled[i];
            if (def.startTurn == turnIndex) {
                var go = def.eventHandlerPrefab != null
                    ? Instantiate(def.eventHandlerPrefab, def.worldPos, Quaternion.identity)
                    : new GameObject($"EventHandler_{def.eventId}");

                var handler = go.GetComponent<ICombatEvent>();
                if (handler == null) handler = go.AddComponent<NoOpEvent>();

                (handler as MonoBehaviour).transform.position = def.worldPos;
                handler.Arm(def, _ctx);
                _active.Add((def, handler));
                _scheduled.RemoveAt(i);
            }
        }

        foreach (var a in _active) a.handler.Tick(turnIndex);

        for (int i = _active.Count - 1; i >= 0; --i) {
            var def = _active[i].def;
            if (turnIndex >= def.startTurn + def.durationTurns) {
                _active[i].handler.Disarm();
                _active.RemoveAt(i);
            }
        }
    }

    private IEnumerable<IBattleActor> DefaultEnumerateActors() {
        var behaviours = FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (var behaviour in behaviours) {
            if (behaviour is IBattleActor actor) {
                yield return actor;
            }
        }
    }

    private void RaiseTelegraph(HazardEventRuntimeInfo info) {
        OnEventTelegraph?.Invoke(info);
    }
}
