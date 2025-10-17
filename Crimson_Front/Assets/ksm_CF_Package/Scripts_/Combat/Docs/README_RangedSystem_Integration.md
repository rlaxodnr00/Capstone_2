# Crimson Front — Ranged System **Integration Guide** (for teammates)

> Unity **6000.0.40f1**, **2D Physics** 기준. 이 문서는 “다른 팀원들이 빠르게 붙일 수 있도록” **파라미터 주입(속도/중력)** 과 **게이지 배율 사용법**에 집중합니다.

---

## 1) 구성 요약
- **궤도 프리뷰**: `CF_TrajectoryPreview` (LineRenderer 기반)
- **각도 UI**: `CF_AngleGaugeUI` (슬라이더 + 좌/우 버튼/길게누르기 지원)
- **대미지 게이지**: `CF_DamageGaugeUI` (왕복 바, 배율 3단계)
- **컨트롤러**: `CF_RangedAttackController` (각도 → 프리뷰 갱신 → 게이지 확정 → 발사)

> 모든 스크립트는 `Assets/CrimsonFront/Combat/Ranged/Scripts/` 에 있습니다.

---

## 2) 빠른 연결(필수만)
```csharp
// 스킬 선택 시 (예: Ranged 스킬 선택 직후)
rangedCanvas.SetActive(true);               // UI 켜기
controller.SetAngleDeg(45f);                // 초기 각도 & 프리뷰 갱신
// (필요 시) 속도/중력은 인스펙터에서 미리 세팅
```

각도 확정 → 대미지 시작 → Confirm(정지) → **자동 발사**는 패키지 기본 UI로 처리됩니다.

---

## 3) 궤도 프리뷰에 **속도/중력** 주입하기

### A) 인스펙터로 고정값 세팅(가장 간단)
- `CF_RangedAttackController` 인스펙터에서:
  - **Speed** = 투사체 초기 속도(예: 12)
  - **Gravity Scale** = `Physics2D.gravity`에 곱해지는 배수(예: 1.0)
- 각도 변경 시 컨트롤러가 자동으로 `preview.Draw()`를 호출합니다.

### B) 런타임에 스킬별로 변경(권장, 패치 1줄 추가)
런타임 변경을 깔끔히 하려면 컨트롤러에 **세터**를 1개 추가하세요.

```csharp
// CF_RangedAttackController.cs 안에 메서드 추가
public void SetBallistics(float newSpeed, float newGravityScale)
{
    speed = newSpeed;
    gravityScale = newGravityScale;
    // 이미 조준 중이었다면 프리뷰 갱신
    SetAngleDeg(currentDeg);
}
```

사용 예:
```csharp
// 스킬 데이터에서 속도/중력 읽어와 주입
controller.SetBallistics(skill.ProjectileSpeed, skill.GravityScale);
controller.SetAngleDeg(skill.DefaultAngleDeg); // 프리뷰 즉시 갱신
```

### C) 공식/참고
- 포물선 위치: `p(t) = p0 + v0 * t + 0.5 * g * t^2`
- 여기서 `g = Physics2D.gravity * gravityScale`  
- 초기 속도 벡터: `v0 = speed * (cos θ, sin θ)`  
  (좌/우 전환은 컨트롤러가 `transform.localScale.x` 부호로 반영)

---

## 4) **게이지 배율**(Damage Gauge Multiplier) 사용법

### A) 기본값
- Perfect = **1.00**
- Good = **0.75**
- Poor = **0.50**  
구역은 `CF_DamageGaugeUI` 인스펙터에서 변경 가능합니다.

### B) 최종 대미지 계산 예
```
finalDamage =
  skill.BaseDamage        // 스킬 기본 공격력
  × multiplier            // 게이지 배율(1.00 / 0.75 / 0.50)
  × 공격자 버프/크리/속성 보정
  × 피격자 방어/저항 보정
```

### C) 배율을 코드로 받는 패턴(추천 패치 3줄)
현재 컨트롤러는 `BeginDamageGauge()`에서 내부적으로 게이지 확정 람다를 **할당**하며, 확정 순간 **즉시 발사**합니다.  
팀에서 배율을 외부 시스템(전투 로그/사운드/카메라 셰이크 등)에 **방출(Event)** 하고 싶다면 아래처럼 **이벤트 1개**를 추가하세요.

```csharp
// CF_RangedAttackController.cs 상단에
public event System.Action<float, string> OnShot; // (multiplier, label)

// BeginDamageGauge 내부 할당 부분을 다음처럼 수정
gauge.onLocked = (mult, tag) =>
{
    pendingMultiplier = mult;
    Fire();
    OnShot?.Invoke(mult, tag); // ← 외부로 배율/라벨 알림
    gauge.Hide();
    preview.Hide();
};
```

사용 예:
```csharp
controller.OnShot += (mult, tag) =>
{
    float dmg = skill.BaseDamage * mult * ComputeAttackModifiers(attacker, target);
    ApplyDamage(target, dmg);
    CombatLog.Print($"{attacker.name} shot: {tag} x{mult:0.00}, dmg={dmg:0}");
};
```

> **중요**: `damageUI.onLocked`에 외부에서 다시 할당(=)하면 컨트롤러 내부 발사가 **사라질 수** 있습니다.  
> 이벤트 패치 방식(위 `OnShot`)이 안전합니다.

---

## 5) 게이지 난이도/피드백 조절
- `CF_DamageGaugeUI.speed` : 마커 왕복 속도(높을수록 난이도 ↑)
- `poor/good/perfect` (Vector2) : 각 구간의 0~1 범위
- UI 피드백(색/텍스트/사운드)은 `OnShot` 구독에서 구간명(`label`)으로 분기

---

## 6) 상태 흐름과 호출 지점
1. **스킬 선택**: `rangedCanvas.SetActive(true);`
2. **파라미터 주입(선택)**: `controller.SetBallistics(speed, gravityScale);`
3. **초기 각도 세팅**: `controller.SetAngleDeg(initDeg);` (프리뷰 표시)
4. **각도 확정**: UI의 “각도 선택” 버튼 (또는 코드로 버튼 invoke)
5. **게이지 시작**: UI의 “대미지 결정” 버튼 → `controller.BeginDamageGauge(damageUI)` 내부 호출
6. **확정/발사**: 게이지 Confirm → `OnShot(mult, label)`(이벤트 패치 시) → 정리

---

## 7) 흔한 실수 체크
- **2D/3D 혼용 금지**: 본 패키지는 2D 전용(`Rigidbody2D`, `Collider2D`). 3D 콜라이더는 충돌하지 않음.
- **Layer Collision Matrix**: *Projectile ↔ Ground*가 켜져 있어야 충돌/프리뷰 감지가 정상.
- **연속 충돌**: 투사체 `Rigidbody2D.collisionDetectionMode = Continuous` 권장(빠른 탄 튜널링 방지).
- **Z 좌표**: 2D 오브젝트는 Z=0 근처로 정렬.

---

## 8) 예시 코드 — 스킬 구조와 주입

```csharp
[System.Serializable]
public class RangedSkill
{
    public string Name;
    public float BaseDamage = 20f;
    public float ProjectileSpeed = 12f;
    public float GravityScale = 1.0f;
    public float DefaultAngleDeg = 45f;
}

// 사용 예
void UseRangedSkill(RangedSkill skill)
{
    rangedCanvas.SetActive(true);
    controller.SetBallistics(skill.ProjectileSpeed, skill.GravityScale);
    controller.SetAngleDeg(skill.DefaultAngleDeg);

    // (이벤트 패치 시) 배율 수신
    controller.OnShot += (mult, label) =>
    {
        float dmg = skill.BaseDamage * mult; // 여기에 버프/방어 계산 추가
        ApplyDamage(currentTarget, dmg);
    };
}
```

---

## 9) FAQ
**Q. 바람/외력은 어떻게 넣나요?**  
A. 프리뷰 계산식에서 수평 가속 `a_wind`를 더해 `p(t) = p0 + v0 t + 0.5 (g + a_wind) t^2` 꼴로 확장하세요.

**Q. 3D 전환은?**  
A. `Physics2D` → `Physics`, `Vector2` → `Vector3`, 충돌/레이/콜백을 3D 버전으로 치환이 필요합니다.

---

Happy hacking!
