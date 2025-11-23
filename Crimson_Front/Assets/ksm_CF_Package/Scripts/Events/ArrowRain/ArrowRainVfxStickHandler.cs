using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct ArrowRainVfxStickOptions
{
    public LayerMask terrainMask;
    public GameObject stuckArrowPrefab;
    public Vector3 fallbackScale;
    public Vector3 forwardAxis;
    public float embedDepth;
    public float minLifetime;
    public float maxLifetime;
    public int maxConcurrent;
    public float randomTwist;
    public bool killParticleOnImpact;
}
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
public class ArrowRainVfxStickHandler : MonoBehaviour
{
    private static readonly List<ParticleCollisionEvent> CollisionEvents = new List<ParticleCollisionEvent>();

    [Header("Stick Visual")]
    public GameObject stuckArrowPrefab;
    public Vector3 fallbackScale = Vector3.one;
    public Vector3 forwardAxis = Vector3.down;
    [Min(0f)] public float embedDepth = 0.05f;
    [Range(0f, 30f)] public float randomTwist = 5f;

    [Header("Lifetime")]
    [Min(0.1f)] public float minStickLifetime = 1f;
    [Min(0.1f)] public float maxStickLifetime = 3f;
    [Min(1)] public int maxConcurrent = 30;

    [Header("Collision")]
    public LayerMask terrainMask = ~0;
    public bool killParticleOnImpact = true;

    [Header("Audio")]
    public AudioClip impactClip;
    [Range(0f, 1f)] public float impactVolume = 0.8f;

    private readonly List<GameObject> _activeArrows = new List<GameObject>();
    private ParticleSystem _particleSystem;
    private ParticleSystemRenderer _particleRenderer;

    private void Awake()
    {
        _particleSystem = GetComponent<ParticleSystem>();
        _particleRenderer = GetComponent<ParticleSystemRenderer>();
        RefreshCollisionModule();
    }

    public void ApplyRuntimeOptions(ArrowRainVfxStickOptions options)
    {
        terrainMask = options.terrainMask;
        if (options.stuckArrowPrefab != null)
            stuckArrowPrefab = options.stuckArrowPrefab;
        fallbackScale = options.fallbackScale == Vector3.zero ? Vector3.one : options.fallbackScale;
        forwardAxis = options.forwardAxis.sqrMagnitude <= 0.001f ? Vector3.down : options.forwardAxis.normalized;
        embedDepth = Mathf.Max(0f, options.embedDepth);
        minStickLifetime = Mathf.Max(0.05f, options.minLifetime);
        maxStickLifetime = Mathf.Max(minStickLifetime, options.maxLifetime);
        maxConcurrent = Mathf.Max(1, options.maxConcurrent);
        randomTwist = Mathf.Max(0f, options.randomTwist);
        killParticleOnImpact = options.killParticleOnImpact;
        RefreshCollisionModule();
    }

    private void RefreshCollisionModule()
    {
        if (_particleSystem == null)
            return;

        var main = _particleSystem.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var collision = _particleSystem.collision;
        collision.enabled = true;
        collision.sendCollisionMessages = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision2D;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.collidesWith = terrainMask;
        collision.lifetimeLoss = killParticleOnImpact ? 1f : 0f;
        collision.dampen = killParticleOnImpact ? 1f : 0.5f;
        collision.bounce = 0f;
    }

    private void OnParticleCollision(GameObject other)
    {
        if (_particleSystem == null)
            return;

        if (((1 << other.layer) & terrainMask.value) == 0)
            return;

        int count = ParticlePhysicsExtensions.GetCollisionEvents(_particleSystem, other, CollisionEvents);
        if (count == 0)
            return;

        for (int i = 0; i < count; i++)
        {
            var collision = CollisionEvents[i];
            if (impactClip != null)
                AudioSource.PlayClipAtPoint(impactClip, collision.intersection, impactVolume);
            
            SpawnStuckArrow(collision);
        }
    }

    private void SpawnStuckArrow(ParticleCollisionEvent collisionEvent)
    {
        var instance = CreateArrowInstance();
        if (instance == null)
            return;

        Vector3 normal = collisionEvent.normal.sqrMagnitude <= 0.001f
            ? Vector3.up
            : collisionEvent.normal.normalized;
        Vector3 alignedForward = -normal;
        Quaternion rotation = Quaternion.FromToRotation(GetForwardReference(), alignedForward);
        if (randomTwist > 0.001f)
        {
            float twist = Random.Range(-randomTwist, randomTwist);
            rotation = Quaternion.AngleAxis(twist, normal) * rotation;
        }

        instance.transform.SetParent(null);
        instance.transform.position = collisionEvent.intersection + (-normal * embedDepth);
        instance.transform.rotation = rotation;
        instance.transform.localScale = fallbackScale;

        RegisterArrowInstance(instance);
    }

    private GameObject CreateArrowInstance()
    {
        if (stuckArrowPrefab != null)
            return Instantiate(stuckArrowPrefab);

        if (_particleRenderer == null || _particleRenderer.mesh == null)
            return null;

        var go = new GameObject("ArrowRain_StuckArrow");
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = _particleRenderer.mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = _particleRenderer.sharedMaterials;
        return go;
    }

    private void RegisterArrowInstance(GameObject instance)
    {
        _activeArrows.Add(instance);
        CleanupOverflow();

        float ttl = Random.Range(minStickLifetime, maxStickLifetime);
        if (ttl > 0f)
        {
            Destroy(instance, ttl); // ensure cleanup even if handler dies early
            StartCoroutine(DestroyArrowLater(instance, ttl));
        }
        else
            RemoveArrow(instance);
    }

    private IEnumerator DestroyArrowLater(GameObject arrow, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (arrow != null)
            Destroy(arrow);
        RemoveArrow(arrow);
    }

    private void CleanupOverflow()
    {
        while (_activeArrows.Count > maxConcurrent)
        {
            var oldest = _activeArrows[0];
            _activeArrows.RemoveAt(0);
            if (oldest != null)
                Destroy(oldest);
        }
    }

    private void RemoveArrow(GameObject arrow)
    {
        _activeArrows.Remove(arrow);
    }

    private Vector3 GetForwardReference()
    {
        return forwardAxis.sqrMagnitude <= 0.001f ? Vector3.down : forwardAxis.normalized;
    }

    private void OnDisable()
    {
        CleanupInactive();
    }

    private void CleanupInactive()
    {
        for (int i = _activeArrows.Count - 1; i >= 0; i--)
        {
            if (_activeArrows[i] == null)
                _activeArrows.RemoveAt(i);
        }
    }
}
