# 강풍(Global Wind) 이벤트 가이드

이 문서는 강풍 이벤트를 게임에 배치하고, 이동 시 행동력(AP) 소모량에 바람 효과를 반영하는 방법을 초심자의 시선에서 설명합니다. 코드에 익숙하지 않은 분도 이해할 수 있도록 개념 설명과 함께 간단한 예제를 제공합니다.

---

## 1. 강풍 이벤트의 핵심 기능

- 전투 전체에 적용되는 바람 방향과 세기를 정의합니다.
- 캐릭터 이동 방향에 따라 행동력(AP) 소모량이 자동으로 조정됩니다.
  - 순풍(바람과 같은 방향) → AP 감소
  - 역풍(바람과 반대 방향) → AP 증가
  - 측풍(직각 방향) → 별도의 배율 적용
- `GlobalWindService`와 `BattleContext`가 현재 바람 상태를 전역으로 공유하므로 다른 시스템에서 쉽게 값을 참조할 수 있습니다.

---

## 2. 강풍 이벤트를 사용하기 위한 준비물

1. **HazardEventDef (스크립터블 오브젝트)**  
   - 강풍 이벤트의 일정, 위치, 파라미터를 정의합니다.  
   - `eventHandlerPrefab`에 `GlobalWindEvent`가 붙은 프리팹을 지정하세요.  
   - `p` 필드를 통해 바람 방향과 배율 값을 쉽게 덮어쓸 수 있습니다.

2. **CF_EventManager**  
   - `Schedule(def)`를 호출하면 지정한 턴에 이벤트를 자동으로 Arm합니다.  
   - Arm된 이벤트는 매 턴 `Tick()`을 호출받고, 끝나면 Disarm됩니다.

3. **GlobalWindService**  
   - 현재 바람 상태를 저장하는 전역 서비스입니다.  
   - 이동 로직에서 `GetAdjustedCost`로 보정된 AP를 바로 계산할 수 있습니다.

---

## 3. 인스펙터에서 조정할 수 있는 주요 파라미터

| 항목 | 설명 | 기본 예시 |
| --- | --- | --- |
| `defaultWindDirection` | 기본 바람 방향(X, Y) | `(1, 0)` → 오른쪽으로 부는 바람 |
| `withWindCostMultiplier` | 순풍 이동 시 AP 배율 | `0.75` |
| `againstWindCostMultiplier` | 역풍 이동 시 AP 배율 | `1.5` |
| `crossWindCostMultiplier` | 측풍 이동 시 AP 배율 | `1.0` |
| `crossDotThreshold` | 순풍/역풍으로 간주할 최소 코사인 값 | `0.25` (약 75°) |

> `HazardEventDef.p` 필드(`f1`, `f2`, `i1`, `i2`, `f3`, `i3`, `s1`)를 사용하면 이벤트마다 다른 바람 방향과 배율을 입력할 수 있습니다. 예를 들어 `p.s1 = "NE"`는 북동풍, `p.i1 = 80`은 순풍 배율 0.8을 의미합니다.

---

## 4. 이동 행동력(AP)에 강풍 적용하기

강풍이 활성화되면 `GlobalWindService`가 현재 상태를 기억하고 있습니다. 이동 로직에서 한 줄만 추가하면 보정된 AP 값을 얻을 수 있습니다.

```csharp
using UnityEngine;

public class SampleMover : MonoBehaviour
{
    public float baseApCostPerTile = 4f;

    public float GetApCostForMove(Vector2 currentPos, Vector2 targetPos)
    {
        var moveDir = (targetPos - currentPos).normalized;
        // 강풍이 없으면 기본값을, 있으면 자동으로 배율을 곱해줍니다.
        return GlobalWindService.GetAdjustedCost(moveDir, baseApCostPerTile);
    }
}
```

- `moveDir`은 현재 위치에서 다음 위치로 이동하려는 방향입니다.
- 강풍이 없으면 `baseApCostPerTile` 그대로 반환되고, 강풍이 있으면 순풍/역풍/측풍에 맞춰 자동으로 배율이 적용됩니다.

### BattleContext를 사용하는 경우

이미 전투 컨텍스트를 참조하고 있다면 다음처럼 배율만 가져와 곱할 수도 있습니다.

```csharp
if (ctx.ActiveWind is GlobalWindState wind)
{
    apCost *= wind.EvaluateMultiplier(moveDir);
}
```

- `ActiveWind`는 현재 바람 상태가 있으면 값을, 없으면 `null`을 돌려줍니다.
- `EvaluateMultiplier`는 이동 방향에 대응하는 배율만 계산합니다.

> 2D 횡스크롤처럼 좌우 이동만 있는 게임에서는 결과적으로 순풍/역풍 배율만 사용되고 측풍 배율은 거의 영향을 주지 않습니다.

---

## 5. 바람 상태 변화를 감지해 UI/효과 갱신하기

바람 상태가 켜지고 꺼지는 순간을 감지하려면 `GlobalWindService.WindChanged` 이벤트에 구독하면 됩니다.

```csharp
void OnEnable()
{
    GlobalWindService.WindChanged += OnWindChanged;
}

void OnDisable()
{
    GlobalWindService.WindChanged -= OnWindChanged;
}

void OnWindChanged(GlobalWindState? state)
{
    if (state.HasValue)
    {
        Debug.Log($"바람 방향: {state.Value.direction}, 순풍 배율: {state.Value.withWindMultiplier}");
        // UI 갱신, 사운드 재생 등
    }
    else
    {
        Debug.Log("바람이 멈췄습니다.");
    }
}
```

`BattleContext.OnGlobalWindChanged`에 구독해도 동일한 알림을 받을 수 있습니다.

---

## 6. 자주 묻는 질문

**Q. 지금 강풍이 켜져 있는지 어떻게 확인하나요?**  
A. `GlobalWindService.HasActiveWind`나 `GlobalWindService.Current != null`을 확인하면 됩니다.

**Q. 이동 코드가 따로 손보지 않아도 자동으로 적용되나요?**  
A. 아닙니다. 강풍은 “배율 정보”만 제공합니다. 실제 이동 코드에서 `GetAdjustedCost` 또는 `EvaluateMultiplier`를 호출해야 효과가 반영됩니다.

**Q. 여러 이벤트가 동시에 바람을 바꾸면 어떻게 되나요?**  
A. 가장 마지막으로 `GlobalWindService.Activate`를 호출한 이벤트가 현재 바람을 덮어씁니다. 필요하다면 강풍 이벤트가 끝날 때 `GlobalWindService.Deactivate`가 호출되어 상태가 초기화되는지 확인하세요.

---

## 7. 상황별 설정 예시

### 7.1 왼쪽에서 오른쪽으로 부는 바람 (WindDirection = (1, 0))
- 의미: 오른쪽(+X)으로 이동하면 순풍으로 AP가 감소하고, 왼쪽(-X)으로 이동하면 역풍으로 AP가 증가합니다.
- 설정 방법  
  - 인스펙터에서 `defaultWindDirection`을 `(1, 0)`으로 두거나 `p.s1 = "E"`를 입력합니다.
  - 코드 예시는 다음과 같습니다.

```csharp
var def = ScriptableObject.Instantiate(baseWindDef);
def.eventId = "Wind_East";
def.startTurn = 3;
def.durationTurns = 4;
def.p.s1 = "E"; // (1,0)과 동일
CF_EventManager.Instance.Schedule(def);
```

### 7.2 오른쪽에서 왼쪽으로 부는 바람 (WindDirection = (-1, 0))
- 좌우 이동만 있는 게임에서 오른쪽에서 왼쪽으로 부는 바람은 `(-1, 0)` 또는 `"W"`로 지정해야 합니다. `(0, 1)`은 위쪽(+Y) 방향이므로 좌우 이동에는 측풍으로만 적용됩니다.
- 설정 코드 예시:

```csharp
var def = ScriptableObject.Instantiate(baseWindDef);
def.eventId = "Wind_West";
def.startTurn = 5;
def.durationTurns = 3;
def.p.s1 = "W"; // (-1,0)과 동일
CF_EventManager.Instance.Schedule(def);
```

### 7.3 바람 세기가 다른 이벤트 (AP 소모 배율 조정)
- 순풍/역풍/측풍 배율은 각각 `withWindCostMultiplier`, `againstWindCostMultiplier`, `crossWindCostMultiplier`로 설정할 수 있습니다. 이벤트마다 다른 값을 주려면 `HazardEventDef.p` 값을 덮어쓰면 됩니다.
- 예시는 다음과 같습니다.

```csharp
var def = ScriptableObject.Instantiate(baseWindDef);
def.eventId = "Wind_StrongEast";
def.startTurn = 8;
def.durationTurns = 2;
def.p.s1 = "E";
def.p.i1 = 60;  // 순풍 배율 0.60
def.p.i2 = 200; // 역풍 배율 2.00
def.p.f3 = 1.2f; // 측풍 배율 1.2
CF_EventManager.Instance.Schedule(def);
```

> 모든 예시는 `CF_EventManager.Instance.Schedule(def)`를 호출해 등록합니다. 지정한 턴이 되면 `GlobalWindEvent`가 자동으로 Arm되고, `GlobalWindService`를 통해 전역 바람 상태가 활성화됩니다.

---

## 8. 테스트 체크리스트

- 이벤트가 예정한 턴에 실제로 발동하는지 확인합니다.
- 순풍/역풍 방향으로 이동해 AP가 서로 다르게 소비되는지 확인합니다.
- 강풍이 해제될 때(`Disarm`) AP 비용이 정상값으로 돌아오는지 확인합니다.
- UI나 사운드가 있다면 `WindChanged` 알림을 받아 적절히 갱신되는지 확인합니다.
- 2D 횡스크롤이라면 측풍 배율이 결과에 영향을 주지 않는지 한 번 더 검증해 보세요.

---

필요한 내용을 참고해 프로젝트에 맞게 강풍 이벤트를 커스터마이즈해 보세요. 문제가 발생하면 `GlobalWindService.Current` 값을 로그로 확인해 현재 등록된 바람 상태를 점검하는 것이 도움이 됩니다.
