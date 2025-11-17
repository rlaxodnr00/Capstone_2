using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine; // CharacterBaseInfo, Mathf를 사용하기 위해 'using' 추가

/// <summary>
/// 캐릭터의 초기 데이터를 전달하기 위한 간단한 구조체입니다.
/// (GameObject 대신 PhotonView.ViewID를 사용합니다)
/// </summary>
public struct CharacterInitialData
{
    public int CharacterID;
    public GameObject CharacterObject; // CharacterBaseInfo를 가져오기 위해 임시 사용
}

/// <summary>
/// 속도 기반 턴 타임라인을 계산하고 관리하는 핵심 로직 클래스입니다.
/// (MonoBehaviour가 아닙니다)
/// </summary>
public class TimelineCalculator
{
    /// <summary>
    /// 타임라인에서 관리될 '미래의 턴' 항목입니다.
    /// </summary>
    private class TurnEntry
    {
        public int CharacterID;
        public float CharacterSpeed; // 속도 변경을 반영하기 위해 저장
        public float LastTurnTime;   // 이 캐릭터가 마지막으로 행동한 '글로벌 시계'
        public float ActionTime;     // 이 턴이 실행될 '글로벌 시계' 시간 (LastTurnTime + ActionCost)

        // 행동 비용(시간) 계산
        public float CalculateActionCost()
        {
            // [요구사항] 속도가 높으면 턴이 자주 돌아옴 (행동 비용이 낮아짐)
            const float ACTION_COST_BASE = 5000f; // 이 값을 조절하여 게임 템포 조절
            if (CharacterSpeed <= 0) return 99999f;
            return ACTION_COST_BASE / CharacterSpeed;
        }
    }

    // --- 설정값 ---
    private const float ROUND_DURATION = 100f; // [요구사항] 100 '시간'마다 1 라운드
    private const float GAME_END_TIME = 3000f; // [요구사항] 30 라운드 * 100 = 3000

    // --- 상태 변수 ---
    private List<TurnEntry> timeline = new List<TurnEntry>();
    private float globalClock = 0f;
    private System.Random rng = new System.Random(); // UnityEngine.Random 대신 사용

    /// <summary>
    /// 전투 시작 시 모든 캐릭터의 초기 속도를 받아 타임라인을 구성합니다.
    /// (사용자 정의 속도 보정 로직 포함)
    /// </summary>
    public void Initialize(IEnumerable<CharacterInitialData> allCharacters)
    {
        timeline.Clear();
        globalClock = 0f;

        // 속도 보정값 리스트: [+1, +2, -1, -2]을 랜덤 셔플
        List<int> speedOffsets = new List<int> { 1, 2, -1, -2 };
        ShuffleList(speedOffsets);
        int index = 0;

        foreach (var characterData in allCharacters)
        {
            if (characterData.CharacterObject == null) continue;

            // 1. CharacterBaseInfo에서 기본 속도 가져오기 (사용자 로직)
            float baseSpeed = 10f;
            CharacterBaseInfo baseInfo = characterData.CharacterObject.GetComponent<CharacterBaseInfo>();
            if (baseInfo != null)
            {
                baseSpeed = Mathf.Max(0.1f, baseInfo.speed);
            }

            // 2. 1회용 속도 보정 (사용자 로직)
            float offset = 0f;
            if (index < speedOffsets.Count)
            {
                offset = speedOffsets[index];
            }
            float finalSpeed = baseSpeed + offset;
            index++;

            // 3. 타임라인 엔트리 생성
            var entry = new TurnEntry
            {
                CharacterID = characterData.CharacterID,
                CharacterSpeed = finalSpeed, // 이 속도를 기반으로 첫 턴 및 향후 턴 계산
                LastTurnTime = 0f
            };

            // 4. 첫 턴의 ActionTime 계산 (0 + 행동 비용)
            entry.ActionTime = entry.CalculateActionCost();
            timeline.Add(entry);
        }

        // 5. ActionTime 기준으로 타임라인 정렬
        SortTimeline();
    }

    /// <summary>
    /// 다음 턴을 수행할 캐릭터의 ID를 반환하고, 해당 캐릭터의 '다음' 턴을 타임라인에 등록합니다.
    /// </summary>
    public int GetNextTurnCharacterID()
    {
        if (timeline.Count == 0) return -1; // 턴 수행할 캐릭터 없음

        TurnEntry currentTurn = timeline[0];
        timeline.RemoveAt(0);

        globalClock = currentTurn.ActionTime;

        currentTurn.LastTurnTime = globalClock;
        currentTurn.ActionTime = globalClock + currentTurn.CalculateActionCost();

        timeline.Add(currentTurn);
        SortTimeline();

        return currentTurn.CharacterID;
    }

    /// <summary>
    /// [요구사항 1] 특정 캐릭터의 속도가 변경되었을 때(버프/디버프) 호출됩니다.
    /// </summary>
    public void UpdateCharacterSpeed(int characterID, float newSpeed)
    {
        TurnEntry target = timeline.Find(t => t.CharacterID == characterID);
        if (target == null) return;

        target.CharacterSpeed = newSpeed;
        target.ActionTime = target.LastTurnTime + target.CalculateActionCost();

        SortTimeline();
    }

    /// <summary>
    /// [요구사항 1] 현재 턴 순서 미리보기를 반환합니다. (최대 5개: 현재 1 + 다음 4)
    /// </summary>
    public List<int> GetTurnPreview(int count = 5)
    {
        return timeline.Take(count).Select(entry => entry.CharacterID).ToList();
    }

    /// <summary>
    /// [요구사항 2] 현재 글로벌 시계를 기준으로 몇 라운드인지 반환합니다.
    /// </summary>
    public int GetCurrentRound()
    {
        return 1 + (int)(globalClock / ROUND_DURATION);
    }

    /// <summary>
    /// [요구사항 2] 게임 종료 조건 (3000 '시간' 초과)에 도달했는지 확인합니다.
    /// </summary>
    public bool IsGameEndConditionMet()
    {
        if (timeline.Count == 0) return true;
        // 다음 턴이 시작될 시간이 3000 이상이면 게임 종료
        return timeline[0].ActionTime >= GAME_END_TIME;
    }

    /// <summary>
    /// 타임라인을 ActionTime(시간) 오름차순으로 정렬합니다.
    /// </summary>
    private void SortTimeline()
    {
        timeline.Sort((a, b) => a.ActionTime.CompareTo(b.ActionTime));
    }

    // 단순 리스트 셔플 유틸 (Fisher-Yates) - System.Random 사용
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
}