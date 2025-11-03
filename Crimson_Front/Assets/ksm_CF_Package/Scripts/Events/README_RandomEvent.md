## 랜덤 환경 이벤트 가이드

이 문서는 **환경 이벤트를 무작위로 배치**하여 전투 상황을 다채롭게 만드는 방법을 설명합니다.  
난이도 조절, 긴장감 유도, 재플레이성 향상 등을 위해 기획 의도에 맞는 이벤트를 구성할 수 있습니다.

---

### 1. 핵심 구성요소

- **CF_EventManager**  
  전투 중 활성화되는 모든 환경 이벤트를 관리합니다. `Schedule()`에 등록된 이벤트만 추적하며, 설정된 시작 턴이 되면 자동으로 `Arm()`이 호출됩니다.

- **HazardEventDef (ScriptableObject)**  
  이벤트 정체성, 발동 시점, 피해 범위, 추가 파라미터 등을 정의하는 템플릿입니다. 새 이벤트는 보통 기존 SO를 복제한 뒤 세부 수치를 조정해서 사용합니다.

- **ICombatEvent / LightningCloudEvent**  
  실제 전투 씬에서 동작하는 스크립트입니다. `HazardEventDef`가 어떤 핸들러 프리팹을 가리키느냐에 따라 번개, 독구름 등 다양한 연출을 실행합니다.

- **GlobalWindEvent**  
  강풍 방향에 따라 이동 행동력(AP) 소모량을 조절하는 신규 이벤트입니다. 이벤트가 발동하면 `GlobalWindService`와 `BattleContext.SetGlobalWind()`에 상태를 공유해 다른 시스템이 손쉽게 값을 참조할 수 있습니다.

---

### 2. 기본 제작 절차

1. **HazardEventDef 준비**  
   프로젝트 뷰에서 새 SO를 만들고 `eventHandlerPrefab`에 원하는 이벤트 핸들러 프리팹을 연결합니다.
2. **맵/게임 로직에서 스케줄링**  
   원하는 시점에 `CF_EventManager.Schedule(def)`를 호출하면, 매니저가 적절한 턴에 해당 이벤트를 자동으로 활성화합니다.
3. **파라미터 조정**  
   `durationTurns`, `worldPos`, `p` 구조체 등 세부 값을 채워 게임 디자인 의도에 맞게 조율합니다.

---

### 3. 실행 흐름 요약

1. 게임이 시작되면 GameManager(또는 유사한 컨트롤러)가 이번 라운드에 등장할 이벤트 목록을 구성합니다.
2. 각 이벤트는 `ScriptableObject.Instantiate`로 복제하여 개별 설정(시작 턴, 좌표 등)을 부여합니다.
3. 준비가 끝난 이벤트는 `CF_EventManager.Schedule()`에 등록합니다.
4. 매 턴 `OnTurnStart`가 호출될 때, 시작 턴이 도래한 이벤트는 `Arm()` → `Tick()` 순으로 실행되고, 지속 시간이 끝나면 `Disarm()` 됩니다.

---

### 4. 샘플 코드

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public CF_EventManager eventManager;
    public List<HazardEventDef> eventPool;
    public int minEvents = 2;
    public int maxEvents = 5;
    public int seed = 1234;

    private System.Random rng;

    private void Start()
    {
        rng = new System.Random(seed);
        eventManager = CF_EventManager.Instance;

        int count = rng.Next(minEvents, maxEvents + 1);
        for (int i = 0; i < count; i++)
        {
            var baseDef = eventPool[rng.Next(eventPool.Count)];
            var def = ScriptableObject.Instantiate(baseDef);

            def.eventId = $"{baseDef.eventId}_{i}";
            def.startTurn = rng.Next(1, 6);
            def.worldPos = PickRandomValidPosition();

            eventManager.Schedule(def);
        }
    }

    public void OnTurnStart(int turn)
    {
        if (rng.NextDouble() < 0.3)
        {
            var baseDef = eventPool[rng.Next(eventPool.Count)];
            var def = ScriptableObject.Instantiate(baseDef);

            def.eventId = $"{baseDef.eventId}_Turn{turn}";
            def.startTurn = turn + 1;
            def.worldPos = PickRandomValidPosition();

            eventManager.Schedule(def);
        }
    }

    private Vector2 PickRandomValidPosition()
    {
        float x = (float)rng.NextDouble() * 10f - 5f;
        float y = (float)rng.NextDouble() * 10f - 5f;
        return new Vector2(x, y);
    }
}
```

---

### 5. 테스트 체크리스트

- GameManager와 CF_EventManager가 동일한 씬에 존재하는지 확인하십시오.
- 준비한 `eventPool`에 번개/강풍 등 사용할 SO를 드래그해 둡니다.
- 플레이 모드에서 콘솔 로그(`Debug.Log`)를 통해 이벤트가 언제 스케줄되는지 추적합니다.
- 동일 시드로 반복 테스트 후, 다른 시드를 적용해 조합 변화를 점검합니다.

---

### 6. 자주 묻는 질문

**Q. 이벤트가 특정 위치에만 반복해서 등장합니다.**  
A. `PickRandomValidPosition()` 등 위치 선정 로직에 지형/디자인 규칙을 반영했는지 확인하고, 필요하면 맵 데이터 기반의 후보 리스트를 구축하는 것을 추천합니다.

**Q. 이벤트 개수가 너무 많거나 적습니다.**  
A. `minEvents`, `maxEvents`, `OnTurnStart` 확률 값을 조절해 밸런스를 맞추십시오.

**Q. 이벤트 종류를 상황에 따라 제한하고 싶습니다.**  
A. `eventPool`을 라운드 조건에 맞게 변경하거나, 스케줄 입력 단계에서 `CF_EventManager.IsActive(eventId)`로 중복 여부를 제어할 수 있습니다.

---

### 7. 다음 단계 제안

- `CF_EventPlanner` 등 별도 모듈에서 복잡한 배치 로직을 캡슐화해 GameManager를 간결하게 유지하십시오.
- 강풍과 같은 글로벌 효과는 UI/사운드 시스템과 연동해 플레이어에게 명확한 피드백을 제공하십시오.
- QA 단계에서는 디버그 UI나 콘솔 명령을 활용해 특정 이벤트를 강제로 소환/제거하면서 동작을 검증하는 것을 권장합니다.

---

### 8. 강풍(GlobalWindEvent) 가이드

- **핵심 기능**  
  정해진 방향으로 부는 바람을 정의하고, 이동 방향에 따라 행동력(AP) 소모 배율을 조정합니다. 순풍 이동 시 비용 감소, 역풍 이동 시 비용 증가, 측풍은 별도 배율을 사용합니다.

- **파라미터 설정**  
  - Inspector 기본값  
    - `defaultWindDirection`: 기본 풍향 벡터.  
    - `withWindCostMultiplier`: 순풍(바람과 같은 방향) 이동 시 배율.  
    - `againstWindCostMultiplier`: 역풍 이동 시 배율.  
    - `crossWindCostMultiplier`: 측풍(직각 방향) 이동 시 배율.  
    - `crossDotThreshold`: 순/역풍으로 판정할 최소 cos 값(0~0.95).  
  - `HazardEventDef.p` 필드로 런타임 덮어쓰기  
    - `f1`, `f2`: 풍향 벡터(X, Y) 재정의.  
    - `f3`: 측풍 이동 배율.  
    - `i1`, `i2`: 순풍/역풍 배율을 100배 스케일(예: 75 → 0.75)로 입력.  
    - `i3`: 순/역풍 임계값을 0~100 범위로 입력(예: 25 → 0.25).  
    - `s1`: `"N"`, `"SW"`, `"1,0.5"` 등 문자열 형태 풍향도 지원합니다.

- **연출 요소**  
  - `windVisualPrefab`을 지정하면 이벤트 위치에 연출용 프리팹을 배치하고 바람 방향에 맞춰 회전시킵니다.  
  - `windLoopClip`을 설정하면 이벤트 지속 동안 루프 사운드를 재생합니다.

- **시스템 연동**  
  - 이벤트가 `Arm()`되면 `GlobalWindService.Activate()`와 `BattleContext.SetGlobalWind()`가 호출되어 현재 풍향 정보가 공유됩니다.  
  - 이동/AI 시스템은 `GlobalWindService.GetAdjustedCost(moveDir, baseCost)`로 즉시 보정된 행동력 값을 계산할 수 있습니다.  
  - 바람 상태 변화를 감지하려면 `GlobalWindService.WindChanged` 또는 `BattleContext.OnGlobalWindChanged`에 구독하십시오.  
  - `Disarm()` 시에는 바람 정보가 자동으로 해제되므로, 연동 시스템에서 상태 초기화를 수행할 필요가 있는지 확인하십시오.

- **디자인 팁**  
  - 순풍 배율을 1보다 작게, 역풍 배율을 1보다 크게 설정하면 직관적인 체감이 가능합니다.  
  - 측풍 배율은 1로 두고, 순/역풍만 크게 조절하면 부담 없는 난이도 조정을 할 수 있습니다.  
  - 번개, 독구름 등 다른 이벤트와 동시에 등장할 때는 `areaRadius`나 지속 턴을 조절해 과도한 페널티가 겹치지 않도록 주의하십시오.

---

필요에 따라 위 내용을 기반으로 추가 이벤트를 설계하거나, 기존 이벤트의 파라미터를 조합해 보다 풍부한 전투 상황을 만들어 보십시오.
