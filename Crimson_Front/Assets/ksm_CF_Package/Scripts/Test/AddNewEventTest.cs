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

    [Header("실행 트리거")]
    [Tooltip("씬 시작 후 일정 시간이 지나면 자동으로 한 번 실행합니다.")]
    public bool triggerAutomatically = true;

    [Tooltip("씬 시작 후 자동 실행을 지연시킬 시간(초)")]
    public float autoTriggerDelaySeconds = 3f;

    [Tooltip("지정한 키를 누르면 즉시 이벤트를 스케줄합니다.")]
    public KeyCode manualTriggerKey = KeyCode.T;

    private bool _autoTriggered;
    private System.Random _rng;

    private void Awake()
    {
        // 테스트용 난수 발생기. 필요하면 BattleContext의 rng를 주입해도 무방합니다.
        _rng = new System.Random();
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
    }

    /// <summary>
    /// 이벤트 풀에서 하나를 무작위로 골라 스케줄합니다.
    /// </summary>
    public void TryScheduleRandomEvent()
    {
        if (CF_EventManager.Instance == null)
        {
            Debug.LogWarning("[AddNewEventTest] CF_EventManager.Instance가 존재하지 않습니다.");
            return;
        }

        if (eventPool == null || eventPool.Count == 0)
        {
            Debug.LogWarning("[AddNewEventTest] eventPool이 비어 있습니다. Inspector에서 이벤트를 추가하세요.");
            return;
        }

        // 1. 이벤트 풀에서 무작위로 하나 선택
        var entry = eventPool[_rng.Next(eventPool.Count)];
        if (entry == null || entry.template == null)
        {
            Debug.LogWarning("[AddNewEventTest] 선택한 EventConfig 또는 template이 비어 있습니다.");
            return;
        }

        // 2. 템플릿을 복제해 스케줄링용 인스턴스를 생성
        var def = ScriptableObject.Instantiate(entry.template);

        // 3. 이벤트 고유 ID를 갱신해 중복을 피합니다.
        string uniqueSuffix = Guid.NewGuid().ToString("N").Substring(0, 6);
        def.eventId = $"{entry.template.eventId}_{uniqueSuffix}";

        // 4. 시작 턴과 지속 턴을 이벤트 종류에 따라 계산
        (int startMin, int startMax) = ResolveRange(entry.overrideStartRange, entry.minStartTurn, entry.maxStartTurn, defaultMinStartTurn, defaultMaxStartTurn);
        (int durationMin, int durationMax) = ResolveRange(entry.overrideDurationRange, entry.minDuration, entry.maxDuration, defaultMinDuration, defaultMaxDuration);

        def.startTurn = RandomRangeInclusive(startMin, startMax);
        def.durationTurns = Mathf.Max(1, RandomRangeInclusive(durationMin, durationMax));

        // 5. 이벤트 유형에 맞는 추가 파라미터를 조정합니다.
        ConfigureSpecialParams(def, entry);

        // 6. 이벤트를 스케줄링 큐에 등록합니다.
        CF_EventManager.Instance.Schedule(def);

        Debug.Log($"[AddNewEventTest] 이벤트 스케줄 완료: {def.eventId} (startTurn={def.startTurn}, duration={def.durationTurns})");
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
