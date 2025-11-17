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
            OnTelegraph = (info) => OnEventTelegraph?.Invoke(info),
            OnEnvIcon = (id, remain) => CF_EnvUI.UpdateIcon(id, remain),
            rng = new System.Random(12345),
            CurrentTurn = 0
        };
    }

    public void InjectContext(BattleContext ctx) { _ctx = ctx; }

    public int CurrentTurn => _ctx != null ? _ctx.CurrentTurn : 0;

    public void Schedule(HazardEventDef def) { _scheduled.Add(def); }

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

    // 턴 시스템에서 턴 시작 시 호출
    public void OnTurnStart(int turnIndex) {
        _ctx.CurrentTurn = turnIndex;

        // 새 이벤트 Arm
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

        // Tick
        foreach (var a in _active) a.handler.Tick(turnIndex);

        // 자동 Disarm
        for (int i = _active.Count - 1; i >= 0; --i) {
            var def = _active[i].def;
            if (turnIndex >= def.startTurn + def.durationTurns) {
                _active[i].handler.Disarm();
                _active.RemoveAt(i);
            }
        }
    }

    private IEnumerable<IBattleActor> DefaultEnumerateActors() {
    // Include: 비활성 오브젝트까지, SortMode.None: 정렬 없이 빠르게
    var behaviours = FindObjectsByType<MonoBehaviour>(
        FindObjectsInactive.Include, FindObjectsSortMode.None);

    foreach (var b in behaviours) {
        if (b is IBattleActor a) yield return a;
    }
}

}
