## 랜덤 환경 이벤트 가이드

이 문서는 번개 구름과 같은 **환경 이벤트를 매 판 무작위로 등장**시키기 위한 설계 아이디어와 구현 예시를 정리한 안내서입니다.  
프로그래밍 경험이 많지 않은 팀원도 흐름을 이해하고, 필요한 설정을 따라 할 수 있도록 작성했습니다.

---

### 1. 기본 개념 이해하기

- **CF_EventManager**  
  전투 중 발생하는 모든 환경 이벤트를 관리합니다. `Schedule()`로 등록된 이벤트만 추적하며, 지정된 턴이 되면 자동으로 실행합니다.

- **HazardEventDef (스크립터블 오브젝트)**  
  이벤트의 종류, 시작 턴, 지속 시간, 피해량, 범위, 프리팹 등의 데이터를 담고 있는 템플릿입니다.  
  한 번 만들어 둔 SO 자산은 여러 번 복사해서 사용할 수 있습니다.

- **ICombatEvent / LightningCloudEvent**  
  실제로 게임 안에서 동작하는 스크립트입니다. `HazardEventDef`가 어떤 프리팹을 가리키느냐에 따라 번개, 화염 등 다양한 연출을 실행합니다.

---

### 2. 왜 랜덤 이벤트가 필요한가?

- 플레이할 때마다 새로운 긴장감과 변수를 추가할 수 있습니다.
- 기획자가 원하는 이벤트 조합을 확률적으로 등장시켜, 지나치게 반복적인 패턴을 줄여 줍니다.
- 게임 난이도나 밸런스를 테스트할 때도 다양한 상황을 쉽게 만들어 볼 수 있습니다.

---

### 3. 준비 사항

1. **이벤트 풀 구성**  
   프로젝트 뷰에서 `HazardEventDef` SO를 여러 개 만들어 각각 다른 설정(예: 번개/얼음/독가스 등)을 갖도록 준비합니다.  
   각 SO의 `eventHandlerPrefab`에는 해당 이벤트를 처리할 프리팹(예: `LightningCloudEvent`가 붙어 있는 프리팹)을 지정해야 합니다.

2. **GameManager 또는 유사 컨트롤러**  
   턴 흐름을 알고 있는 매니저 스크립트가 필요합니다. 이 스크립트가 `CF_EventManager.Instance.Schedule(def)`를 호출해 이벤트를 예약합니다.

3. **맵 정보(Optional)**  
   이벤트를 배치할 수 있는 좌표를 모아둔 `CF_MapProfile`이나 자체 리스트가 있다면 위치 추첨 시 활용할 수 있습니다.

---

### 4. 작동 흐름 요약

1. 게임이 시작되면, GameManager가 랜덤 함수를 이용해 **이번 판에 등장할 이벤트 목록**을 정합니다.
2. 선택된 이벤트를 `HazardEventDef` 기반으로 복제(혹은 새로 생성)하고, 시작 턴과 좌표를 채워 넣습니다.
3. `CF_EventManager.Schedule()`로 예약하면, 매 턴마다 이벤트 매니저가 시작 턴을 체크해 자동으로 실행합니다.
4. 추가로, 플레이 도중에도 조건을 만족하면 새 이벤트를 즉석에서 생성하고 즉시 예약할 수 있습니다.

---

### 5. 샘플 코드

아래 코드는 GameManager가 랜덤 이벤트를 준비하고, 턴마다 확률적으로 추가 이벤트를 만드는 예시입니다.  
주석을 따라가면서 읽어 보세요.

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public CF_EventManager eventManager;     // 씬에 있는 CF_EventManager 참조
    public List<HazardEventDef> eventPool;   // 후보 이벤트 SO 목록
    public int minEvents = 2;                // 한 판에 최소 등장할 이벤트 수
    public int maxEvents = 5;                // 한 판에 최대 등장할 이벤트 수
    public int seed = 1234;                  // 테스트 재현을 위한 시드 값

    private System.Random rng;

    private void Start()
    {
        rng = new System.Random(seed);
        eventManager = CF_EventManager.Instance;

        // 1) 이번 판에 등장할 이벤트 수 확정
        int count = rng.Next(minEvents, maxEvents + 1);

        for (int i = 0; i < count; i++)
        {
            // 2) 풀에서 무작위 SO 하나 선택
            var baseDef = eventPool[rng.Next(eventPool.Count)];

            // 3) 원본을 보존하기 위해 복제본 생성
            var def = ScriptableObject.Instantiate(baseDef);

            // 4) 복제본에 이번 판 전용 설정 덮어쓰기
            def.eventId = $"{baseDef.eventId}_{i}";
            def.startTurn = rng.Next(1, 6);              // 1~5턴 사이 랜덤
            def.worldPos = PickRandomValidPosition();    // 좌표 지정

            // 5) CF_EventManager에 예약
            eventManager.Schedule(def);
        }
    }

    public void OnTurnStart(int turn)
    {
        // 6) 매 턴 30% 확률로 추가 이벤트 예약
        if (rng.NextDouble() < 0.3)
        {
            var baseDef = eventPool[rng.Next(eventPool.Count)];
            var def = ScriptableObject.Instantiate(baseDef);

            def.eventId = $"{baseDef.eventId}_Turn{turn}";
            def.startTurn = turn + 1;                    // 다음 턴에 발동
            def.worldPos = PickRandomValidPosition();

            eventManager.Schedule(def);
        }
    }

    private Vector2 PickRandomValidPosition()
    {
        // 실제 게임에서는 맵 데이터에서 유효 타일을 골라야 합니다.
        // 여기서는 단순화를 위해 특정 범위 내에서 랜덤 좌표를 반환합니다.
        float x = (float)rng.NextDouble() * 10f - 5f;
        float y = (float)rng.NextDouble() * 10f - 5f;
        return new Vector2(x, y);
    }
}
```

#### 코드 핵심 포인트

- **이벤트 풀(eventPool)**: 모든 후보 SO를 리스트에 넣어 두고 랜덤으로 뽑습니다.  
- **ScriptableObject.Instantiate**: 원본 SO를 수정하지 않도록 복제본을 만든 뒤, 시작 턴과 좌표를 덮어씁니다.  
- **Schedule 호출**: 매니저에 등록만 하면, 해당 턴이 되었을 때 자동으로 `LightningCloudEvent` 같은 핸들러가 실행됩니다.  
- **OnTurnStart**: 전투 시스템에서 턴이 시작될 때 GameManager도 함께 호출되도록 연결해야 합니다. (예: `CF_EventManager.OnTurnStart` 직후에 GameManager의 `OnTurnStart`를 실행)

---

### 6. 테스트 방법

1. GameManager와 CF_EventManager가 같은 씬에 있는지 확인합니다.  
2. GameManager의 `eventPool`에 번개 이벤트 SO들을 드래그해 넣습니다.  
3. 플레이 모드에서 콘솔 로그(`Debug.Log`)를 통해 예약 시점과 피해 적용 로그(`[DemoActor] ... took ...`)를 확인합니다.  
4. 시드를 고정하면 같은 랜덤 시퀀스를 재현할 수 있고, 시드를 변경하면 완전히 새로운 조합을 시험해 볼 수 있습니다.

---

### 7. 자주 묻는 질문

**Q. 번개가 항상 같은 위치에서 떨어지는 것 같아요.**  
A. `PickRandomValidPosition()`에서 실제 맵 데이터를 사용하도록 수정해야 합니다. 맵 타일 리스트나 플레이어 반경 등을 고려한 위치 선택 로직을 구현하세요.

**Q. 이벤트가 너무 자주/드물게 등장합니다.**  
A. `minEvents`, `maxEvents`, `OnTurnStart`의 확률(예제에서는 30%)을 조정해 밸런스를 맞출 수 있습니다.

**Q. 이벤트 종류를 제한하고 싶어요.**  
A. `eventPool`을 상황에 따라 바꿔 주면 됩니다. 예를 들어 보스 전에는 특정 SO만 넣는 식으로 조절할 수 있습니다.

---

### 8. 다음 단계 제안

- `CF_EventPlanner` 같은 별도 클래스에서 위치 선정과 난수 로직을 담당하게 만들어 GameManager를 깔끔하게 유지하세요.
- 이벤트가 겹쳐서 너무 혼란스러울 경우, `CF_EventManager.IsActive(eventId)`를 이용해 중복을 막거나, 턴 제한을 추가하는 것도 좋습니다.
- QA나 밸런스 팀이 쉽게 테스트할 수 있도록, 시드를 입력받는 UI나 콘솔 명령을 제공하는 것도 추천합니다.

---

이 문서를 참고하여 팀이 원하는 방식으로 랜덤 환경 이벤트를 설계하고, 게임 플레이에 다양성을 더해 보세요!
