using System.Collections.Generic;
using UnityEngine;

public class LightningCloudEvent : HazardEventBase
{
    [Header("Prefabs / Visuals")]
    public GameObject cloudPrefab;         // 구름(상단에 떠 있는 비주얼)
    public GameObject telegraphPrefab;     // 경고용 바닥 링(깜빡임 등)
    public GameObject strikePrefab;        // 실제 번개 기둥 / 전기 스파크

    [Header("Audio (optional)")]
    public AudioClip sfxWarn;              // 경고용 낮은 천둥
    public AudioClip sfxStrike;            // 낙뢰 사운드
    public float sfxVolume = 0.9f;

    [Header("Timing")]
    [Tooltip("낙뢰 N턴 전에 경고 시작(>=0). 예: 1이면 직전 턴부터 경고.")]
    public int warnTurns = 1;

    [Header("Offsets")]
    public Vector2 cloudOffset;
    public Vector2 telegraphOffset;

    [Header("Ground Targeting")]
    [Tooltip("Raycast layers used to detect the terrain surface.")]
    public LayerMask groundLayerMask = ~0;
    [Tooltip("Height above the requested strike point to begin the probe.")]
    public float groundRayStartHeight = 6f;
    [Tooltip("Additional distance to keep probing downward if the request started underground.")]
    public float groundRaycastDistance = 25f;


    [Header("Camera Shake (optional)")]
    public float shakeIntensity = 0.4f;
    public float shakeDuration = 0.18f;

    [Header("Random Placement")]
    public bool sampleGroundBoundsAtRuntime = true;
    public LayerMask groundLayer;
    public Vector2 fallbackMin = new Vector2(-30f, -2f);
    public Vector2 fallbackMax = new Vector2( 30f,  5f);

    private Vector2 _groundMin, _groundMax;
    private bool _boundsReady;

    private GameObject _cloudGO;
    private GameObject _telegraphGO;
    private GameObject _strikeGO;

    private int _strikeTurn;       // 낙뢰가 실제로 떨어지는 턴 (사라지기 직전)
    private int _warnStartTurn;    // 경고 시작 턴
    private bool _didStrike;
    private Vector2 _strikeGroundPos;

    private void Awake()
    {
        if (sampleGroundBoundsAtRuntime)
        (_groundMin, _groundMax, _boundsReady) = TryDetectGroundBounds();
    else
    {
        _groundMin = fallbackMin;
        _groundMax = fallbackMax;
        _boundsReady = true;
    }
    }

    public override void Arm(HazardEventDef def, BattleContext ctx)
    {
        base.Arm(def, ctx);
        var basePos = _boundsReady
            ? SampleRandomStrikePoint(_def.worldPos)
            : _def.worldPos;

        _strikeGroundPos = ResolveGroundStrikePosition(basePos);

        // strikeTurn = startTurn + duration - 1 (다음 턴에 Disarm되도록)
        _strikeTurn = def.startTurn + Mathf.Max(1, def.durationTurns) - 1;
        _warnStartTurn = Mathf.Max(def.startTurn, _strikeTurn - Mathf.Max(0, warnTurns));

        // 구름 생성 (반드시 worldPos 위에 스폰)
        if (cloudPrefab != null)
        {
            var cloudPos = (Vector3)(_strikeGroundPos + cloudOffset);
            _cloudGO = Instantiate(cloudPrefab, cloudPos, Quaternion.identity);
        }

        // 경고는 지금 턴이 warnStartTurn 이상일 때부터 표시
        if (_ctx.CurrentTurn >= _warnStartTurn && telegraphPrefab != null)
        {
            var telegraphPos = (Vector3)(_strikeGroundPos + telegraphOffset);
            _telegraphGO = Instantiate(telegraphPrefab, telegraphPos, Quaternion.identity);
            TryPlayOneShot(sfxWarn);
        }
    }

    private Vector2 SampleRandomStrikePoint(Vector2 defaultPos)
    {
        if (_ctx?.rng == null)
            return defaultPos;

        float rx = (float)_ctx.rng.NextDouble();
        float ry = (float)_ctx.rng.NextDouble();
        float x = Mathf.Lerp(_groundMin.x, _groundMax.x, rx);
        float y = Mathf.Lerp(_groundMin.y, _groundMax.y, ry);
        return new Vector2(x, y + groundRayStartHeight);
    }

    private (Vector2 min, Vector2 max, bool ok) TryDetectGroundBounds()
    {
        var colliders = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        bool found = false;
        Bounds agg = default;

        foreach (var col in colliders)
        {
            if (((1 << col.gameObject.layer) & groundLayer.value) == 0)
                continue;

            if (!found) { agg = col.bounds; found = true; }
            else { agg.Encapsulate(col.bounds); }
        }

        return found
            ? (new Vector2(agg.min.x, agg.min.y), new Vector2(agg.max.x, agg.max.y), true)
            : (fallbackMin, fallbackMax, false);
    }

    public override void Tick(int currentTurn)
    {
        base.Tick(currentTurn);

        // 1) 경고 시작 시점 도달했는데 아직 안 깔렸다면 지금 생성
        if (_telegraphGO == null && currentTurn >= _warnStartTurn && telegraphPrefab != null && !_didStrike)
        {
            var telegraphPos = (Vector3)(_strikeGroundPos + telegraphOffset);
            _telegraphGO = Instantiate(telegraphPrefab, telegraphPos, Quaternion.identity);
            TryPlayOneShot(sfxWarn);
        }

        // 2) 타격 턴이면 낙뢰 발생 (한 번만)
        if (!_didStrike && currentTurn == _strikeTurn)
        {
            DoStrike();
            _didStrike = true;

            // 경고 링 제거(맞기 직전까지만 보이고 타격 순간엔 제거)
            if (_telegraphGO != null) Destroy(_telegraphGO);
        }

        // 3) 다음 턴(= EventManager가 Disarm 호출 직전)엔 구름/번개 자취가 남아 있다가 자연스레 Disarm로 정리
    }

    private void DoStrike()
    {
        // 비주얼 & 사운드
        if (strikePrefab != null)
        {
            var lightningPos = (Vector3)(_strikeGroundPos + cloudOffset);
            _strikeGO = Instantiate(strikePrefab, lightningPos, Quaternion.identity);
            if (_strikeGO.TryGetComponent(out LightningStrike strike))
            {
                strike.SetImpactPoint((Vector3)_strikeGroundPos);
            }
        }
        TryPlayOneShot(sfxStrike);
        // TryShakeCamera();

        // ?? ?? ??? ??
        if (_ctx?.IsAuthoritative ?? true)
        {
            IEnumerable<IBattleActor> actors = _ctx?.EnumerateActors != null ? _ctx.EnumerateActors() : null;
            ApplyDamageInRadius(actors, _strikeGroundPos, _def.areaRadius, _def.damage);
        }
    }

    public override void Disarm()
    {
        // 낙뢰 후 다음 턴에 매니저가 호출 → 모든 비주얼 정리
        if (_telegraphGO != null) Destroy(_telegraphGO);
        if (_strikeGO != null) Destroy(_strikeGO);
        if (_cloudGO != null) Destroy(_cloudGO);

        base.Disarm();
    }

    private void ApplyDamageInRadius(IEnumerable<IBattleActor> actors, Vector2 center, float radius, DamageProfile dmg)
    {
        float r = Mathf.Max(0.01f, radius);

        bool appliedToActors = false;

        if (actors != null)
        {
            foreach (var a in actors)
            {
                if (a == null)
                {
                    continue;
                }

                var dist = Vector2.Distance(a.Position, center);
                if (dist <= r)
                {
                    var health = TryGetHealth(a);
                    if (health != null)
                    {
                        health.ApplyDamageNetworked(dmg);
                    }
                    else
                    {
                        a.ApplyDamage(dmg);
                    }
                }
            }

            appliedToActors = true;
        }

        if (appliedToActors)
        {
            return;
        }

        foreach (var health in FindAllHealthTargets())
        {
            if (health != null && Vector2.Distance(health.transform.position, center) <= r)
                health.ApplyDamageNetworked(dmg);
        }
    }

    private void TryPlayOneShot(AudioClip clip)
    {
        if (clip == null) return;
        // 간단 원샷(장면에 AudioSource 준비 안 됐어도 동작)
        AudioSource.PlayClipAtPoint(clip, (Vector3)_strikeGroundPos, sfxVolume);
    }

    // private void TryShakeCamera()
    // {
    //     // 선택: 카메라 흔들림 유틸이 있으면 호출
    //     var shaker = Object.FindFirstObjectByType<SimpleCameraShake>(FindObjectsInactive.Exclude);
    //     if (shaker != null) shaker.Shake(shakeIntensity, shakeDuration);
    // }

    private Vector2 ResolveGroundStrikePosition(Vector2 desiredPos)
    {
        float startHeight = Mathf.Max(0.1f, groundRayStartHeight);
        float probeDistance = Mathf.Max(startHeight, groundRaycastDistance);
        Vector2 origin2D = desiredPos + Vector2.up * startHeight;
        RaycastHit2D hit2D = Physics2D.Raycast(origin2D, Vector2.down, probeDistance, groundLayerMask);
        if (hit2D.collider != null)
        {
            return new Vector2(desiredPos.x, hit2D.point.y);
        }

        Vector3 origin3D = new Vector3(desiredPos.x, origin2D.y, 0f);
        if (Physics.Raycast(origin3D, Vector3.down, out var hit3D, probeDistance, groundLayerMask))
        {
            return new Vector2(hit3D.point.x, hit3D.point.y);
        }

        return desiredPos;
    }
}
