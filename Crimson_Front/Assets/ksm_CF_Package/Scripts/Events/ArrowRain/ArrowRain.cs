using System;
using System.Collections.Generic;
using UnityEngine;

public class ArrowRain : HazardEventBase
{
    [Header("Warning Icon")]
    public GameObject warningIconPrefab;
    public Vector3 cameraSpaceOffset = new Vector3(0f, 2.25f, 5f);
    public Gradient warningColorGradient;
    public Color warningStartColor = new Color(1f, 0.95f, 0.6f);
    public Color warningEndColor = new Color(0.9f, 0.2f, 0.1f);
    [Min(0.01f)] public float warningScale = 1f;
    public bool keepIconUpright = true;

    [Header("Arrow Rain Effect")]
    public GameObject arrowRainVfxPrefab;
    public Vector3 arrowRainVfxOffset = Vector3.zero;
    [Min(0f)] public float arrowRainVfxLifetime = 3f;
    public AudioClip arrowRainSfx;
    [Range(0f, 1f)] public float arrowRainSfxVolume = 0.85f;

    [Header("Arrow Stick Settings")]
    public ArrowStickSettings stickSettings = new ArrowStickSettings();

    [Header("Damage")]
    public bool overrideDamage;
    public int overrideDamageAmount = 0;
    public string overrideDamageType = "Physical";

    private ArrowRainWarningIcon _warningIcon;
    private bool _damageTriggered;
    private int _totalDurationTurns = 1;

    public override void Arm(HazardEventDef def, BattleContext ctx)
    {
        base.Arm(def, ctx);

        _totalDurationTurns = Mathf.Max(1, def.durationTurns);
        SpawnWarningIcon();
        UpdateWarningIcon(Mathf.Max(0, _endTurn - ctx.CurrentTurn));
    }

    public override void Tick(int currentTurn)
    {
        base.Tick(currentTurn);

        int remainingTurns = Mathf.Max(0, _endTurn - currentTurn);
        UpdateWarningIcon(remainingTurns);

        if (!_damageTriggered && currentTurn >= _endTurn - 1)
        {
            TriggerArrowRain();
        }
    }

    public override void Disarm()
    {
        ClearWarningIcon();

        if (!_damageTriggered)
        {
            CF_EnvUI.Clear(Id);
        }

        base.Disarm();
    }

    private void SpawnWarningIcon()
    {
        if (warningIconPrefab == null)
            return;

        var cam = Camera.main;
        var instance = Instantiate(warningIconPrefab);
        _warningIcon = instance.GetComponent<ArrowRainWarningIcon>();
        if (_warningIcon == null)
            _warningIcon = instance.AddComponent<ArrowRainWarningIcon>();

        _warningIcon.Initialize(cam, cameraSpaceOffset, _totalDurationTurns, warningColorGradient,
            warningStartColor, warningEndColor, warningScale, keepIconUpright);
    }

    private void UpdateWarningIcon(int remainingTurns)
    {
        if (_warningIcon == null)
            return;

        _warningIcon.UpdateRemainingTurns(remainingTurns);
    }

    private void ClearWarningIcon()
    {
        if (_warningIcon == null)
            return;

        _warningIcon.HideImmediate();
        _warningIcon = null;
    }

    private void TriggerArrowRain()
    {
        _damageTriggered = true;
        ClearWarningIcon();
        CF_EnvUI.Clear(Id);

        if (arrowRainVfxPrefab != null)
        {
            var vfxPos = (Vector3)_def.worldPos + arrowRainVfxOffset;
            var vfx = Instantiate(arrowRainVfxPrefab, vfxPos, Quaternion.identity);
            ConfigureArrowStickHandler(vfx);
            if (arrowRainVfxLifetime > 0f)
                Destroy(vfx, arrowRainVfxLifetime);
        }

        if (arrowRainSfx != null)
        {
            var sfxPos = (Vector3)_def.worldPos;
            AudioSource.PlayClipAtPoint(arrowRainSfx, sfxPos, arrowRainSfxVolume);
        }

        ApplyDamageToAllActors();
    }

    private void ApplyDamageToAllActors()
    {
        if (!(_ctx?.IsAuthoritative ?? true))
        {
            return;
        }

        var profile = ResolveDamageProfile();
        bool appliedToActors = false;

        if (_ctx?.EnumerateActors != null)
        {
            foreach (var actor in SafeEnumerateActors(_ctx.EnumerateActors))
            {
                if (actor == null || !IsActorInRadius(actor))
                {
                    continue;
                }

                var health = TryGetHealth(actor);
                if (health != null)
                {
                    health.ApplyDamageNetworked(profile);
                }
                else
                {
                    actor.ApplyDamage(profile);
                }
            }

            appliedToActors = true;
        }

        if (appliedToActors)
        {
            return;
        }

        float radius = Mathf.Max(0.01f, _def.areaRadius);
        foreach (var health in FindAllHealthTargets())
        {
            if (health == null)
            {
                continue;
            }

            if (Vector2.Distance(health.transform.position, _def.worldPos) <= radius)
            {
                health.ApplyDamageNetworked(profile);
            }
        }
    }

    private DamageProfile ResolveDamageProfile()
    {
        if (!overrideDamage)
            return _def.damage;

        var profile = _def.damage;
        profile.amount = overrideDamageAmount;
        if (!string.IsNullOrWhiteSpace(overrideDamageType))
            profile.type = overrideDamageType;
        return profile;
    }

    private void ConfigureArrowStickHandler(GameObject vfxInstance)
    {
        if (vfxInstance == null || stickSettings == null || !stickSettings.enableStick)
            return;

        var handler = vfxInstance.GetComponentInChildren<ArrowRainVfxStickHandler>();
        if (handler == null)
        {
            var particle = vfxInstance.GetComponentInChildren<ParticleSystem>();
            if (particle == null)
                return;

            handler = particle.gameObject.AddComponent<ArrowRainVfxStickHandler>();
        }

        if (handler == null)
            return;

        var options = new ArrowRainVfxStickOptions
        {
            terrainMask = stickSettings.terrainMask,
            stuckArrowPrefab = stickSettings.stuckArrowPrefab,
            fallbackScale = stickSettings.fallbackScale,
            forwardAxis = stickSettings.forwardAxis,
            embedDepth = stickSettings.embedDepth,
            minLifetime = stickSettings.minLifetime,
            maxLifetime = stickSettings.maxLifetime,
            maxConcurrent = stickSettings.maxConcurrentArrows,
            randomTwist = stickSettings.randomTwist,
            killParticleOnImpact = stickSettings.killParticleOnImpact
        };

        handler.ApplyRuntimeOptions(options);
    }

    [Serializable]
    public class ArrowStickSettings
    {
        public bool enableStick = true;
        public LayerMask terrainMask = ~0;
        public GameObject stuckArrowPrefab;
        public Vector3 fallbackScale = Vector3.one;
        public Vector3 forwardAxis = Vector3.down;
        [Min(0f)] public float embedDepth = 0.08f;
        [Min(0.1f)] public float minLifetime = 1f;
        [Min(0.1f)] public float maxLifetime = 3f;
        [Min(1)] public int maxConcurrentArrows = 30;
        [Range(0f, 30f)] public float randomTwist = 6f;
        public bool killParticleOnImpact = true;
    }

    private static IEnumerable<IBattleActor> SafeEnumerateActors(System.Func<IEnumerable<IBattleActor>> enumerator)
    {
        IEnumerable<IBattleActor> actors = null;
        try
        {
            actors = enumerator?.Invoke();
        }
        catch
        {
            yield break;
        }

        if (actors == null)
            yield break;

        foreach (var actor in actors)
        {
            if (actor != null)
                yield return actor;
        }
    }
}

public class ArrowRainWarningIcon : MonoBehaviour
{
    private Camera _targetCamera;
    private Gradient _gradient;
    private Color _startColor = Color.white;
    private Color _endColor = Color.red;
    private int _totalTurns = 1;
    private bool _keepUpright;
    private SpriteRenderer[] _renderers;

    public void Initialize(Camera camera, Vector3 offset, int totalTurns, Gradient gradient,
        Color startColor, Color endColor, float scale, bool keepUpright)
    {
        _targetCamera = camera;
        _gradient = gradient;
        _startColor = startColor;
        _endColor = endColor;
        _totalTurns = Mathf.Max(1, totalTurns);
        _keepUpright = keepUpright;
        CacheRenderers();

        if (_targetCamera != null)
        {
            transform.SetParent(_targetCamera.transform, false);
            transform.localPosition = offset;
            transform.localRotation = Quaternion.identity;
        }

        transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        ApplyColor(0f);
    }

    public void UpdateRemainingTurns(int remainingTurns)
    {
        float progress;
        if (_totalTurns <= 1)
        {
            progress = 1f;
        }
        else
        {
            float clamped = Mathf.Clamp(remainingTurns, 0, _totalTurns);
            progress = 1f - (clamped / _totalTurns);
        }

        ApplyColor(progress);
    }

    public void HideImmediate()
    {
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (!_keepUpright || _targetCamera == null)
            return;

        transform.rotation = Quaternion.identity;
    }

    private void CacheRenderers()
    {
        if (_renderers != null && _renderers.Length > 0)
            return;

        _renderers = GetComponentsInChildren<SpriteRenderer>();
        if (_renderers == null || _renderers.Length == 0)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null)
                _renderers = new[] { sr };
        }
    }

    private void ApplyColor(float progress)
    {
        var color = EvaluateColor(progress);
        if (_renderers == null)
            return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
                _renderers[i].color = color;
        }
    }

    private Color EvaluateColor(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (_gradient != null && _gradient.colorKeys != null && _gradient.colorKeys.Length > 0)
            return _gradient.Evaluate(progress);

        return Color.Lerp(_startColor, _endColor, progress);
    }
}
