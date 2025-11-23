using System;
using System.Collections.Generic;
using UnityEngine;

public class CF_EventManager : MonoBehaviour {
    public static CF_EventManager Instance { get; private set; }
    private const string LogPrefix = "[CF_EventManager]";

    [Header("Debug")]
    public bool autoWireUI = true;

    private readonly List<(HazardEventDef def, ICombatEvent handler)> _active = new();
    private readonly List<HazardEventDef> _scheduled = new();

    private BattleContext _ctx;
    private readonly List<string> _removedBuffer = new();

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
        Debug.Log($"{LogPrefix} 이벤트 예약 - ID:{def.eventId}, 시작 턴:{def.startTurn}, 지속:{def.durationTurns}, 핸들러:{def.eventHandlerPrefab?.name ?? "(없음)"}");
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
        if (_active.Count > 0) return true;

        int horizon = Mathf.Max(0, turnIndex) + 1;
        foreach (var def in _scheduled) {
            if (def == null) continue;
            if (def.startTurn <= horizon) return true;
        }

        return false;
    }

    public IReadOnlyList<string> OnTurnStart(int turnIndex) {
        _removedBuffer.Clear();
        if (_ctx == null)
        {
            Debug.LogWarning($"{LogPrefix} BattleContext가 준비되지 않아 턴 {turnIndex} 업데이트를 건너뜁니다.");
            return Array.Empty<string>();
        }
        _ctx.CurrentTurn = turnIndex;
        Debug.Log($"{LogPrefix} 턴 시작 처리 - 현재 턴:{turnIndex}, 대기:{_scheduled.Count}, 활성:{_active.Count}");

        for (int i = _scheduled.Count - 1; i >= 0; --i) {
            var def = _scheduled[i];
            if (def.startTurn == turnIndex) {
                Debug.Log($"{LogPrefix} 이벤트 발동 - ID:{def.eventId}, 핸들러:{def.eventHandlerPrefab?.name ?? "(없음)"}");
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
                _removedBuffer.Add(def.eventId);  // ← 이 줄을 추가
                _active.RemoveAt(i);
                Debug.Log($"{LogPrefix} 이벤트 종료 - ID:{def.eventId}");
            }
        }
        return _removedBuffer;
    }

    public void ForceDisarmEvents(IEnumerable<string> eventIds) {
        if (eventIds == null) return;
        foreach (var eventId in eventIds) {
            for (int i = _active.Count - 1; i >= 0; --i) {
                if (_active[i].def.eventId != eventId)
                    continue;

                _active[i].handler.Disarm();
                _active.RemoveAt(i);
                Debug.Log($"{LogPrefix} 강제 종료 - ID:{eventId}");
                break;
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
