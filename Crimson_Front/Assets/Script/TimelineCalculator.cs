using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Photon.Pun;

public struct CharacterInitialData
{
    public int CharacterID;
    public GameObject CharacterObject;
}

/// <summary>
/// 속도 기반 턴 시뮬레이터 (Timeline 방식)
/// </summary>
public class TimelineCalculator
{
    // 내부 턴 관리용 클래스
    private class TurnEntry
    {
        public int CharacterID;
        public int UniqueViewID; //중복 속도 시 방어용
        public float CharacterSpeed;
        public float LastTurnTime;   // 출발 시간
        public float ActionTime;     // 도착 시간 (Last + Cost)

        // 행동 코스트(AC) 계산
        // 공식: AC = (게임 총 속도) / (캐릭터 속도)
        // 예: 속도 100인 캐릭터의 AC = 30000 / 100 = 300
        //     1라운드(100AC) 동안 약 0.33번 행동 (300AC 소모)
        public float CalculateActionCost()
        {
            const float ACTION_COST_BASE = 30000f; // 게임 총 속도
            if (CharacterSpeed <= 0) return 99999f;
            return ACTION_COST_BASE / CharacterSpeed;
        }
    }

    // 예정된 이벤트 목록 (외부에서 주입받거나 관리)
    private class ScheduledEventEntry
    {
        public int RoundNumber;
        public string EventID;
    }
    private List<ScheduledEventEntry> scheduledEvents = new List<ScheduledEventEntry>();

    // --- 설정값 ---
    private const float ROUND_DURATION = 100f; // 100AC = 1라운드
    private const float GAME_END_TIME = 2000f; // 20라운드 * 100AC = 2000AC (게임 종료 시점)

    // --- 상태 변수 ---
    private List<TurnEntry> timeline = new List<TurnEntry>();
    private float globalClock = 0f;
    private System.Random rng;


    // 이벤트를 등록하는 함수 (TurnManager에서 호출)
    public void ScheduleEvent(int roundNumber, string eventID)
    {
        if (roundNumber < 1 || string.IsNullOrWhiteSpace(eventID)) return;

        scheduledEvents.RemoveAll(evt => string.Equals(evt.EventID, eventID, StringComparison.OrdinalIgnoreCase));
        scheduledEvents.Add(new ScheduledEventEntry
        {
            RoundNumber = roundNumber,
            EventID = eventID
        });
    }

    public void UnscheduleEvent(string eventID)
    {
        if (string.IsNullOrWhiteSpace(eventID)) return;
        scheduledEvents.RemoveAll(evt => string.Equals(evt.EventID, eventID, StringComparison.OrdinalIgnoreCase));
    }

    public void ClearScheduledEvents()
    {
        scheduledEvents.Clear();
    }

    /// <summary>
    /// 초기화
    /// </summary>
    /// <param name="allCharacters">모든 캐릭터 데이터</param>
    /// <param name="seed">랜덤 시드 (모든 클라이언트가 동일한 시드를 사용하여 동일한 결과 보장)</param>
    public void Initialize(IEnumerable<CharacterInitialData> allCharacters, int seed)
    {
        timeline.Clear();
        ClearScheduledEvents();
        globalClock = 0f;
        
        // 외부에서 주입받은 시드로 Random 초기화
        rng = new System.Random(seed);

        List<int> speedOffsets = new List<int> { 1, 2, -1, -2 };
        ShuffleList(speedOffsets);
        int index = 0;

        foreach (var characterData in allCharacters)
        {
            // PhotonView 컴포넌트에서 ViewID 가져오기
            int viewID = -1;
            if (characterData.CharacterObject != null)
            {
                var pv = characterData.CharacterObject.GetComponent<PhotonView>();
                if (pv != null) viewID = pv.ViewID;
            }

            // 속도 가져오기 (예외 처리 포함)
            float baseSpeed = 10f;
            var baseInfo = characterData.CharacterObject.GetComponent<CharacterBaseInfo>(); 
            if (baseInfo != null) 
            {
                baseSpeed = baseInfo.speed;
            }

            float offset = (index < speedOffsets.Count) ? speedOffsets[index++] : 0f;
            float finalSpeed = Mathf.Max(1f, baseSpeed + offset);

            var entry = new TurnEntry
            {
                CharacterID = characterData.CharacterID,
                UniqueViewID = viewID,
                CharacterSpeed = finalSpeed,
                LastTurnTime = 0f
            };

            // 첫 턴은 0부터 시작 + 코스트
            entry.ActionTime = entry.CalculateActionCost();
            timeline.Add(entry);
        }

        SortTimeline();
    }

    /// <summary>
    /// 다음 턴을 잡을 캐릭터 ID를 반환하고, 시간을 진행시킵니다.
    /// 턴 종료 시 현재 캐릭터 속도로 AC를 재계산하여 다음 턴 시간을 설정합니다.
    /// </summary>
    public int GetNextTurnCharacterID()
    {
        if (timeline.Count == 0) return -1;

        // 1. 가장 앞에 있는(AC가 가장 작은) 캐릭터를 선택
        TurnEntry currentTurn = timeline[0];
        timeline.RemoveAt(0);

        // 2. 현재 시간(globalClock)을 이 캐릭터의 도착 시간(ActionTime)으로 동기화
        globalClock = currentTurn.ActionTime;

        // 3. 턴 종료 후 다음 턴을 위해 현재 캐릭터 속도로 AC 재계산
        currentTurn.LastTurnTime = globalClock;
        currentTurn.ActionTime = globalClock + currentTurn.CalculateActionCost();

        timeline.Add(currentTurn);
        SortTimeline();

        return currentTurn.CharacterID;
    }

    /// <summary>
    /// UI용 턴 미리보기 리스트를 생성합니다. (캐릭터와 이벤트만 포함, 라운드 마커는 별도 처리)
    /// </summary>
    /// <param name="currentActorID">방금 턴을 잡은(행동 중인) 캐릭터의 ID</param>
    /// <param name="queueCount">대기열에 표시할 개수 (현재 턴 제외)</param>
    public List<TurnPreviewData> GetTurnPreview(int currentActorID, int queueCount = 6)
    {
        // 결과를 담을 임시 리스트
        List<TurnPreviewData> previewList = new List<TurnPreviewData>();
        float baseClock = globalClock;

        // 1. [현재 캐릭터]를 0번 인덱스에 수동으로 추가 (ActionValue = 0)
        // (GetNextTurnCharacterID에서 이미 뒤로 밀려났지만, UI상으론 지금 행동 중이므로 0으로 표시)
        // 사망한 캐릭터는 제외
        if (currentActorID > 0)
        {
            PhotonView currentView = PhotonView.Find(currentActorID);
            if (currentView != null && currentView.gameObject != null)
            {
                // CharacterHealth를 확인하여 사망 여부 체크
                CharacterHealth health = currentView.GetComponent<CharacterHealth>();
                if (health == null || !health.IsDead())
                {
                    previewList.Add(new TurnPreviewData
                    {
                        Type = TurnPreviewData.SlotType.Character,
                        ViewID = currentActorID,
                        ActionValue = 0f,
                        IsMyTurn = true
                    });
                }
            }
        }

        // 2. [대기열 캐릭터들]을 시뮬레이션 기반으로 계산해 queueCount를 보장
        List<TurnPreviewData> futureTurns = new List<TurnPreviewData>();
        List<TurnEntry> tempTimeline = CloneTimelineEntries();
        int safetyCounter = 0;
        const int maxSafetyIterations = 500;

        while (futureTurns.Count < queueCount && tempTimeline.Count > 0 && safetyCounter++ < maxSafetyIterations)
        {
            tempTimeline.Sort(CompareTurnEntries);
            TurnEntry next = tempTimeline[0];
            tempTimeline.RemoveAt(0);

            PhotonView view = PhotonView.Find(next.CharacterID);
            if (view == null || view.gameObject == null)
            {
                continue; // 유효하지 않은 엔트리는 버리고 계속 진행
            }

            CharacterHealth health = view.GetComponent<CharacterHealth>();
            if (health != null && health.IsDead())
            {
                continue; // 사망자는 건너뜀
            }

            float av = Mathf.Max(0f, next.ActionTime - baseClock);
            futureTurns.Add(new TurnPreviewData
            {
                Type = TurnPreviewData.SlotType.Character,
                ViewID = next.CharacterID,
                ActionValue = av,
                IsMyTurn = false
            });

            // 다음 사이클을 위해 시간 진행 및 재삽입
            float nextClock = next.ActionTime;
            next.LastTurnTime = nextClock;
            next.ActionTime = nextClock + next.CalculateActionCost();
            tempTimeline.Add(next);
        }

        // 3. 예약된 이벤트 추가 (기준 시점은 baseClock)
        List<TurnPreviewData> eventEntries = new List<TurnPreviewData>();
        foreach (var evt in scheduledEvents)
        {
            float eventTime = (evt.RoundNumber - 1) * ROUND_DURATION;
            if (eventTime <= baseClock) continue;

            float eventAV = eventTime - baseClock;

            eventEntries.Add(new TurnPreviewData
            {
                Type = TurnPreviewData.SlotType.BattleEvent,
                ViewID = -1,
                ActionValue = eventAV,
                EventID = evt.EventID,
                IsMyTurn = false
            });
        }

        // 4. 대기열과 이벤트를 합쳐 ActionValue 순으로 정렬 후 queueCount만큼 선택
        var combinedFuture = futureTurns
            .Concat(eventEntries)
            .OrderBy(x => x.ActionValue)
            .Take(queueCount)
            .ToList();

        // 5. 현재 턴과 대기열 합치기
        List<TurnPreviewData> finalResult = new List<TurnPreviewData>();
        if (previewList.Count > 0)
        {
            finalResult.Add(previewList[0]); // 현재 턴 캐릭터
        }
        finalResult.AddRange(combinedFuture); // 다음 턴 예측 (ActionValue 작은 순서대로)

        return finalResult;
    }

    /// <summary>
    /// 속도 변경 시 타임라인 즉시 갱신
    /// </summary>
    public void UpdateCharacterSpeed(int characterID, float newSpeed)
    {
        TurnEntry target = timeline.Find(t => t.CharacterID == characterID);
        if (target == null) return;

        // 현재 진행률 비율 계산 (Progress)
        float currentProgress = globalClock - target.LastTurnTime;
        float oldCost = target.CalculateActionCost(); // 기존 총 거리
        float progressPercent = currentProgress / oldCost; // 몇 % 왔는가

        // 속도 업데이트
        target.CharacterSpeed = newSpeed;
        float newCost = target.CalculateActionCost(); // 새로운 총 거리

        // "남은 거리"를 비율에 맞춰 재조정
        // 이미 온 거리 비율만큼은 인정하고, 나머지 거리를 새 속도로 달림
        target.ActionTime = target.LastTurnTime + newCost; 
        
        // (선택) 만약 즉시 재계산 방식을 원하면 아래 주석 해제 (도착 시간만 땡겨짐)
        // target.ActionTime = globalClock + (newCost * (1f - progressPercent));

        SortTimeline();
    }

    /// <summary>
    /// 캐릭터를 타임라인에서 제거합니다 (사망 시 호출)
    /// </summary>
    /// <param name="characterID">제거할 캐릭터의 ViewID</param>
    public void RemoveCharacter(int characterID)
    {
        int removedCount = timeline.RemoveAll(t => t.CharacterID == characterID);
        if (removedCount > 0)
        {
            // 타임라인에서 제거되었으므로 정렬은 필요 없지만, 혹시 모를 상황을 대비해 정렬
            SortTimeline();
        }
    }

    public int GetCurrentRound()
    {
        // 현재 라운드 계산: globalClock이 0~99면 1라운드, 100~199면 2라운드, ...
        // 1900~1999면 20라운드
        int roundIndex = (int)(globalClock / ROUND_DURATION);
        return roundIndex + 1;
    }

    public bool IsGameEndConditionMet()
    {
        // 20라운드 도달 시 종료
        // 20라운드는 globalClock이 1900~1999 사이
        // 20라운드가 시작되면 (globalClock >= 1900) 종료
        // 또는 globalClock이 2000 이상이면 종료 (안전장치)
        int currentRound = GetCurrentRound();
        return currentRound >= 20 || globalClock >= GAME_END_TIME;
    }

    /// <summary>
    /// 현재 라운드 정보와 다음 라운드까지의 행동 값을 반환합니다.
    /// </summary>
    /// <returns>튜플: (현재 라운드 번호, 다음 라운드까지 남은 행동 값)</returns>
    public (int currentRound, float actionValueToNextRound) GetRoundInfo()
    {
        // 현재 시간이 몇 라운드 째인지 계산 (예: 150 시간이면 1라운드 지남 -> 2라운드 중)
        int currentRoundIndex = (int)(globalClock / ROUND_DURATION);
        int currentRound = currentRoundIndex + 1; // 1부터 시작하는 라운드 번호

        // 다음 라운드가 시작되는 절대 시간 (예: 100, 200, 300...)
        float nextRoundStartTime = (currentRoundIndex + 1) * ROUND_DURATION;

        // 다음 라운드까지 남은 시간 (Action Value)
        float actionValueToNextRound = nextRoundStartTime - globalClock;

        // 20라운드 도달 시 다음 라운드까지의 행동 값을 0으로 설정
        // 20라운드가 시작되면 (currentRound >= 20) 더 이상 진행하지 않음
        if (currentRound >= 20 || nextRoundStartTime > GAME_END_TIME)
        {
            actionValueToNextRound = 0f;
        }

        return (currentRound, Mathf.Max(0f, actionValueToNextRound));
    }

    private void SortTimeline()
    {
        timeline.Sort(CompareTurnEntries);
    }

    private void ShuffleList<T>(List<T> list)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(0, n + 1);
            (list[k], list[n]) = (list[n], list[k]);
        }
    }

    private List<TurnEntry> CloneTimelineEntries()
    {
        var clone = new List<TurnEntry>(timeline.Count);
        foreach (var entry in timeline)
        {
            clone.Add(new TurnEntry
            {
                CharacterID = entry.CharacterID,
                UniqueViewID = entry.UniqueViewID,
                CharacterSpeed = entry.CharacterSpeed,
                LastTurnTime = entry.LastTurnTime,
                ActionTime = entry.ActionTime
            });
        }
        return clone;
    }

    private int CompareTurnEntries(TurnEntry a, TurnEntry b)
    {
        int timeCompare = a.ActionTime.CompareTo(b.ActionTime);
        if (timeCompare == 0)
        {
            return a.UniqueViewID.CompareTo(b.UniqueViewID);
        }
        return timeCompare;
    }
}
