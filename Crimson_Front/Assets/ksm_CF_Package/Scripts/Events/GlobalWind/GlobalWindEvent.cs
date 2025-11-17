using System.Globalization;
using UnityEngine;

public class GlobalWindEvent : HazardEventBase
{
    [Header("Wind Settings")]
    public Vector2 defaultWindDirection = Vector2.right;
    [Min(0f)] public float withWindCostMultiplier = 0.75f;
    [Min(0f)] public float againstWindCostMultiplier = 1.5f;
    [Min(0f)] public float crossWindCostMultiplier = 1.0f;
    [Range(0f, 0.95f)] public float crossDotThreshold = 0.25f;

    [Header("Visuals (optional)")]
    public GameObject windVisualPrefab;
    public Vector2 windVisualOffset;
    public bool parentVisualToEvent = true;

    [Header("Audio (optional)")]
    public AudioClip windLoopClip;
    [Range(0f, 1f)] public float windLoopVolume = 0.6f;

    private GameObject _windVisual;
    private AudioSource _loopSource;
    private GlobalWindState _currentState;
    public GlobalWindState CurrentState => _currentState;
    private bool _registered;
    public bool IsRegistered => _registered;


    public override void Arm(HazardEventDef def, BattleContext ctx)
    {
        base.Arm(def, ctx);

        _currentState = BuildState(def);
        GlobalWindService.Activate(_currentState, this);
        _registered = true;
        _ctx?.SetGlobalWind(_currentState);

        if (windVisualPrefab != null)
        {
            var pos = (Vector3)(_def.worldPos + windVisualOffset);
            _windVisual = Instantiate(windVisualPrefab, pos, Quaternion.identity);
            if (parentVisualToEvent && _windVisual != null)
                _windVisual.transform.SetParent(transform, true);
            UpdateVisualOrientation();
        }

        if (windLoopClip != null)
        {
            _loopSource = gameObject.AddComponent<AudioSource>();
            _loopSource.clip = windLoopClip;
            _loopSource.loop = true;
            _loopSource.volume = windLoopVolume;
            _loopSource.Play();
        }
    }

    public override void Tick(int currentTurn)
    {
        base.Tick(currentTurn);
        UpdateVisualOrientation();
    }

    public override void Disarm()
    {
        if (_loopSource != null)
        {
            _loopSource.Stop();
            Destroy(_loopSource);
            _loopSource = null;
        }

        if (_windVisual != null)
        {
            Destroy(_windVisual);
            _windVisual = null;
        }

        if (_registered)
        {
            GlobalWindService.Deactivate(this);
            _ctx?.SetGlobalWind(null);
            _registered = false;
        }

        base.Disarm();
    }

    private GlobalWindState BuildState(HazardEventDef def)
    {
        var direction = defaultWindDirection;
        if (Mathf.Abs(def.p.f1) > 0.0001f || Mathf.Abs(def.p.f2) > 0.0001f)
            direction = new Vector2(def.p.f1, def.p.f2);
        else if (!string.IsNullOrWhiteSpace(def.p.s1) && TryParseDirection(def.p.s1, out var parsedDir))
            direction = parsedDir;

        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector2.right;

        float withMult = withWindCostMultiplier;
        if (def.p.i1 > 0)
            withMult = Mathf.Max(0f, def.p.i1 / 100f);

        float againstMult = againstWindCostMultiplier;
        if (def.p.i2 > 0)
            againstMult = Mathf.Max(0f, def.p.i2 / 100f);

        float crossMult = crossWindCostMultiplier;
        if (def.p.f3 > 0f)
            crossMult = Mathf.Max(0f, def.p.f3);

        float threshold = crossDotThreshold;
        if (def.p.i3 > 0)
            threshold = Mathf.Clamp(def.p.i3 / 100f, 0f, 0.95f);

        return new GlobalWindState
        {
            direction = direction,
            withWindMultiplier = withMult,
            againstWindMultiplier = againstMult,
            crossWindMultiplier = crossMult,
            crossThreshold = threshold
        };
    }

    private void UpdateVisualOrientation()
    {
        var dir = _currentState.direction;
        if (!(dir.sqrMagnitude > 0.0001f))
            return;

        var angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        if (_windVisual != null)
            _windVisual.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        else
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private bool TryParseDirection(string raw, out Vector2 direction)
    {
        direction = Vector2.zero;
        var token = raw.Trim().ToLowerInvariant();
        switch (token)
        {
            case "n":
            case "north":
                direction = Vector2.up;
                return true;
            case "s":
            case "south":
                direction = Vector2.down;
                return true;
            case "e":
            case "east":
                direction = Vector2.right;
                return true;
            case "w":
            case "west":
                direction = Vector2.left;
                return true;
            case "ne":
                direction = (Vector2.up + Vector2.right).normalized;
                return true;
            case "nw":
                direction = (Vector2.up + Vector2.left).normalized;
                return true;
            case "se":
                direction = (Vector2.down + Vector2.right).normalized;
                return true;
            case "sw":
                direction = (Vector2.down + Vector2.left).normalized;
                return true;
        }

        var parts = raw.Split(',');
        if (parts.Length >= 2
            && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
        {
            direction = new Vector2(x, y);
            return direction.sqrMagnitude > 0.0001f;
        }

        return false;
    }
}

