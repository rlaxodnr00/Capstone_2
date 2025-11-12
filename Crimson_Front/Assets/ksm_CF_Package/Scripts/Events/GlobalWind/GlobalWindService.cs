using System;
using UnityEngine;

/// <summary>
/// Runtime description of the global wind effect that movement systems can query.
/// </summary>
public struct GlobalWindState
{
    public Vector2 direction;
    public float withWindMultiplier;
    public float againstWindMultiplier;
    public float crossWindMultiplier;
    public float crossThreshold;

    public float EvaluateMultiplier(Vector2 moveDirection)
    {
        if (direction.sqrMagnitude < 0.0001f || moveDirection.sqrMagnitude < 0.0001f)
            return 1f;

        var normalizedDirection = direction.normalized;
        var normalizedMove = moveDirection.normalized;
        var threshold = Mathf.Clamp(crossThreshold, 0f, 0.95f);

        var dot = Mathf.Clamp(Vector2.Dot(normalizedMove, normalizedDirection), -1f, 1f);
        if (Mathf.Abs(dot) <= threshold)
            return Mathf.Max(0f, crossWindMultiplier);

        if (dot > 0f)
        {
            var t = Mathf.InverseLerp(threshold, 1f, dot);
            return Mathf.Max(0f, Mathf.Lerp(crossWindMultiplier, withWindMultiplier, t));
        }

        {
            var t = Mathf.InverseLerp(-threshold, -1f, dot);
            return Mathf.Max(0f, Mathf.Lerp(crossWindMultiplier, againstWindMultiplier, t));
        }
    }
}

/// <summary>
/// Lightweight singleton to expose the current wind multiplier to gameplay code.
/// </summary>
public static class GlobalWindService
{
    private static GlobalWindState? _state;
    private static WeakReference _owner;

    public static event Action<GlobalWindState?> WindChanged;

    public static bool HasActiveWind => _state.HasValue;

    public static GlobalWindState? Current => _state;
    public static Vector2? CurrentDirection => _state?.direction;
    public static float? CurrentWithWindMultiplier => _state?.withWindMultiplier;

    public static void Activate(GlobalWindState state, object owner)
    {
        state.direction = state.direction.sqrMagnitude > 0.0001f ? state.direction.normalized : Vector2.zero;
        state.crossThreshold = Mathf.Clamp(state.crossThreshold, 0f, 0.95f);

        _state = state;
        _owner = owner != null ? new WeakReference(owner) : null;
        WindChanged?.Invoke(_state);
    }

    public static void Deactivate(object owner)
    {
        if (!_state.HasValue)
            return;

        if (_owner == null || _owner.Target == null || _owner.Target == owner)
        {
            _state = null;
            _owner = null;
            WindChanged?.Invoke(null);
        }
    }

    public static float GetAdjustedCost(Vector2 moveDirection, float baseCost)
    {
        if (!_state.HasValue)
            return baseCost;

        var multiplier = _state.Value.EvaluateMultiplier(moveDirection);
        return baseCost * (multiplier <= 0f ? 0f : multiplier);
    }
}

