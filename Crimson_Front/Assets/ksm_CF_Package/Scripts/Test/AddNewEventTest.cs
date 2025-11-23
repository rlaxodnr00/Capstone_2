using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전투 진행 중 임의로 환경 이벤트를 추가하는 테스트용 컴포넌트입니다.
/// 빈 게임 오브젝트에 붙이고 Inspector에서 이벤트 풀을 설정한 뒤 사용하세요.
/// </summary>
public class AddNewEventTest : MonoBehaviour
{
    [Serializable]
    public class EventConfig
    {
        [Header("기본 정보")]
        [Tooltip("스케줄링에 사용할 HazardEventDef 템플릿 자산")]
        public HazardEventDef template;

        [Header("시작 턴 범위(개별 설정)")]
        [Tooltip("이 이벤트만의 시작 턴 범위를 사용할지 여부")]
        public bool overrideStartRange;

        [Tooltip("overrideStartRange가 true일 때 적용할 최소 시작 턴(포함)")]
        public int minStartTurn = 1;

        [Tooltip("overrideStartRange가 true일 때 적용할 최대 시작 턴(포함)")]
        public int maxStartTurn = 5;

        [Header("지속 턴 범위(개별 설정)")]
        [Tooltip("이 이벤트만의 지속 턴 범위를 사용할지 여부")]
        public bool overrideDurationRange;

        [Tooltip("overrideDurationRange가 true일 때 적용할 최소 지속 턴")]
        public int minDuration = 1;

        [Tooltip("overrideDurationRange가 true일 때 적용할 최대 지속 턴")]
        public int maxDuration = 3;
    }

    [Header("이벤트 풀 (무작위 선택)")]
    [Tooltip("무작위로 골라 스케줄링할 이벤트 설정 목록")]
    public List<EventConfig> eventPool = new();

    [Header("기본 스케줄 범위(공통)")]
    [Tooltip("개별 설정을 사용하지 않는 이벤트에 적용될 최소 시작 턴")]
    public int defaultMinStartTurn = 1;

    [Tooltip("개별 설정을 사용하지 않는 이벤트에 적용될 최대 시작 턴")]
    public int defaultMaxStartTurn = 5;

    [Tooltip("개별 설정을 사용하지 않는 이벤트에 적용될 최소 지속 턴")]
    public int defaultMinDuration = 1;

    [Tooltip("개별 설정을 사용하지 않는 이벤트에 적용될 최대 지속 턴")]
    public int defaultMaxDuration = 3;

    [Header("Loop Settings")]
    [Tooltip("Automatically schedule another event once the current one completes.")]
    public bool chainEvents = true;

    [Tooltip("Delay before triggering the next chained event (seconds).")]
    public float chainDelaySeconds = 0f;

    [Header("실행 트리거")]
    [Tooltip("씬 시작 후 일정 시간이 지나면 자동으로 한 번 실행합니다.")]
    public bool triggerAutomatically = true;

    [Tooltip("씬 시작 후 자동 실행을 지연시킬 시간(초)")]
    public float autoTriggerDelaySeconds = 3f;

    [Tooltip("지정한 키를 누르면 즉시 이벤트를 스케줄합니다.")]
    public KeyCode manualTriggerKey = KeyCode.T;

    [Header("지형 경계 검출")]
    public bool autoDetectLightningBounds = true;
    public LayerMask groundLayer;
    public Vector2 fallbackLightningMin = new Vector2(-10, -2);
    public Vector2 fallbackLightningMax = new Vector2(10, 5);

    // 번개 스폰 영역
    private Vector2 _lightningMin;
    private Vector2 _lightningMax;

    private bool _autoTriggered;
    private System.Random _rng;
    private bool _hasPendingEvent;
    private string _currentEventId;
    private bool _currentEventActivated;
    private bool _manualChainRequested;
    private bool _chainInvocationInProgress;

    private void Awake()
{
    _rng = new System.Random();
    InitializeLightningBounds();
}

private void InitializeLightningBounds()
{
    if (!autoDetectLightningBounds)
    {
        _lightningMin = fallbackLightningMin;
        _lightningMax = fallbackLightningMax;
        return;
    }

    var colliders = FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
    bool found = false;
    Bounds total = new Bounds();

    foreach (var col in colliders)
    {
        if (((1 << col.gameObject.layer) & groundLayer.value) == 0)
            continue;

        if (!found)
        {
            total = col.bounds;
            found = true;
        }
        else
        {
            total.Encapsulate(col.bounds);
        }
    }

    if (found)
    {
        _lightningMin = new Vector2(total.min.x, total.min.y);
        _lightningMax = new Vector2(total.max.x, total.max.y);
    }
    else
    {
        // 지형을 못 찾았으면 안전한 기본값 사용
        _lightningMin = fallbackLightningMin;
        _lightningMax = fallbackLightningMax;
    }
}

    private void Start()
    {
        if (triggerAutomatically && !_autoTriggered)
        {
            _autoTriggered = true;
            // 게임이 일정 시간 진행된 뒤 자동으로 이벤트를 한 번 발생시킵니다.
            Invoke(nameof(TryScheduleRandomEvent), Mathf.Max(0f, autoTriggerDelaySeconds));
        }
    }

    private void Update()
    {
        // 지정한 키를 눌러 수동으로 이벤트를 즉시 스케줄합니다.
        if (manualTriggerKey != KeyCode.None && Input.GetKeyDown(manualTriggerKey))
        {
            TryScheduleRandomEvent();
        }

        MonitorEventChain();
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(TriggerChainedEvent));
    }

    /// <summary>
    /// Picks a random event from the pool and schedules it.
    /// </summary>
    public void TryScheduleRandomEvent()
    {
        if (_hasPendingEvent)
        {
            if (!_chainInvocationInProgress)
            {
                _manualChainRequested = true;
            }
            return;
        }

        var manager = CF_EventManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[AddNewEventTest] CF_EventManager.Instance is missing.");
            return;
        }

        if (eventPool == null || eventPool.Count == 0)
        {
            Debug.LogWarning("[AddNewEventTest] eventPool is empty. Add entries in the Inspector.");
            return;
        }

        // 1. Pick a random entry from the event pool
        var entry = eventPool[_rng.Next(eventPool.Count)];
        if (entry == null || entry.template == null)
        {
            Debug.LogWarning("[AddNewEventTest] Selected EventConfig or template is null.");
            return;
        }

        // 2. Clone the template to create a scheduling instance
        var def = ScriptableObject.Instantiate(entry.template);

        // 3. Refresh the event ID to avoid duplicates
        string uniqueSuffix = Guid.NewGuid().ToString("N").Substring(0, 6);
        def.eventId = $"{entry.template.eventId}_{uniqueSuffix}";

        // 4. Calculate start and duration turns for this event
        (int startMin, int startMax) = ResolveRange(entry.overrideStartRange, entry.minStartTurn, entry.maxStartTurn, defaultMinStartTurn, defaultMaxStartTurn);
        (int durationMin, int durationMax) = ResolveRange(entry.overrideDurationRange, entry.minDuration, entry.maxDuration, defaultMinDuration, defaultMaxDuration);

        int currentTurn = manager.CurrentTurn;
        int startOffset = Mathf.Max(0, RandomRangeInclusive(startMin, startMax));
        def.startTurn = currentTurn + startOffset;
        def.durationTurns = Mathf.Max(1, RandomRangeInclusive(durationMin, durationMax));

        // 5. Adjust extra parameters for the specific event type
        ConfigureSpecialParams(def, entry);

        // 6. Submit the event to the scheduling queue
        manager.Schedule(def);

        Debug.Log($"[AddNewEventTest] Event scheduled: {def.eventId} (startTurn={def.startTurn}, duration={def.durationTurns})");

        _currentEventId = def.eventId;
        _hasPendingEvent = true;
        _currentEventActivated = false;
        _manualChainRequested = false;
        CancelInvoke(nameof(TriggerChainedEvent));
    }

    private void MonitorEventChain()
    {
        if (!_hasPendingEvent || string.IsNullOrEmpty(_currentEventId))
        {
            return;
        }

        var manager = CF_EventManager.Instance;
        if (manager == null)
        {
            _hasPendingEvent = false;
            _currentEventId = null;
            _currentEventActivated = false;
            _manualChainRequested = false;
            CancelInvoke(nameof(TriggerChainedEvent));
            return;
        }

        bool isActive = manager.IsActive(_currentEventId);
        bool isScheduled = manager.IsScheduled(_currentEventId);

        if (isActive)
        {
            _currentEventActivated = true;
            return;
        }

        if (!_currentEventActivated && isScheduled)
        {
            return;
        }

        _hasPendingEvent = false;
        _currentEventId = null;
        _currentEventActivated = false;

        bool shouldChain = chainEvents || _manualChainRequested;
        _manualChainRequested = false;

        if (shouldChain)
        {
            ScheduleChainedEvent();
        }
    }

    private void ScheduleChainedEvent()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        float delay = Mathf.Max(0f, chainDelaySeconds);
        CancelInvoke(nameof(TriggerChainedEvent));
        Invoke(nameof(TriggerChainedEvent), delay);
    }

    private void TriggerChainedEvent()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        _chainInvocationInProgress = true;
        try
        {
            TryScheduleRandomEvent();
        }
        finally
        {
            _chainInvocationInProgress = false;
        }
    }

    /// <summary>
    /// 이벤트 특성에 맞게 추가 파라미터를 세팅합니다.
    /// </summary>
    private void ConfigureSpecialParams(HazardEventDef def, EventConfig entry)
    {
        // 강풍 이벤트라면 바람 방향과 배율을 간단히 랜덤 조정
        if (def.eventHandlerPrefab != null &&
            def.eventHandlerPrefab.GetComponent<GlobalWindEvent>() != null)
        {
            // 좌우 횡스크롤을 가정하여 -1 또는 1 방향 중 하나를 선택
            float dirX = _rng.NextDouble() < 0.5 ? -1f : 1f;
            def.p.f1 = dirX;
            def.p.f2 = 0f;

            // 순풍/역풍 배율을 기본값보다 살짝 조정해 테스트합니다.
            def.p.i1 = 80;  // 순풍 배율 0.80
            def.p.i2 = 150; // 역풍 배율 1.50
        }
        if (def.eventHandlerPrefab != null &&
            def.eventHandlerPrefab.GetComponent<LightningCloudEvent>() != null)
        {
            Vector2 randomPlanar = new Vector2(
                UnityEngine.Random.Range(_lightningMin.x, _lightningMax.x),
                UnityEngine.Random.Range(_lightningMin.y, _lightningMax.y));

            // 2D 게임이면 그대로 사용, 3D 지형이면 레이캐스트로 보정
            Vector3 world = randomPlanar;
        #if UNITY_3D
            var origin = new Vector3(randomPlanar.x, raycastHeight, randomPlanar.y);
            if (Physics.Raycast(origin, Vector3.down, out var hit, raycastHeight * 2f, lightningGroundMask))
                world = new Vector2(hit.point.x, hit.point.z);
        #endif

            def.worldPos = world;
        }

        // 필요한 경우 다른 이벤트 타입에 대한 커스터마이징을 여기에 추가하세요.
    }

    /// <summary>
    /// override 여부에 따라 개별 범위 또는 기본 범위를 반환합니다.
    /// </summary>
    private (int min, int max) ResolveRange(bool useOverride, int overrideMin, int overrideMax, int defaultMin, int defaultMax)
    {
        int min = useOverride ? overrideMin : defaultMin;
        int max = useOverride ? overrideMax : defaultMax;
        if (min > max)
        {
            (min, max) = (max, min);
        }
        return (min, max);
    }

    /// <summary>
    /// 최소/최대가 모두 포함되도록 난수를 반환합니다.
    /// </summary>
    private int RandomRangeInclusive(int minInclusive, int maxInclusive)
    {
        if (minInclusive > maxInclusive)
        {
            (minInclusive, maxInclusive) = (maxInclusive, minInclusive);
        }
        return _rng.Next(minInclusive, maxInclusive + 1);
    }
}
