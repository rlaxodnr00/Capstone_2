# Crimson Front — 원거리 공격 UI/시스템 패키지 v1.0.0

> Unity **6000.0.40f1** 기준. uGUI(Slider/Button/Canvas) 사용.

## 포함 파일
```
Assets/CrimsonFront/Combat/Ranged/
  Scripts/
    CF_TrajectoryPreview.cs
    CF_AngleGaugeUI.cs
    CF_DamageGaugeUI.cs
    CF_RangedAttackController.cs
    CF_RangedAttackUI.cs
    CF_ProjectileDamage.cs
```

## 요구 사항
- 프로젝트 물리: 2D 사용, `Physics2D.gravity` 기본값 또는 커스텀.
- 투사체 프리팹: `Rigidbody2D (Dynamic)`, 적절한 `Collider2D`(Circle/Box), `Continuous` 충돌 권장.
- 유니티 경고: `Collider2D.usedByComposite`는 Unity 6에서 **deprecated**. 본 패키지는 해당 API를 사용하지 않습니다.

---

## 1) 설치
1. 이 패키지 ZIP을 압축 해제 후 `Assets/CrimsonFront/Combat/Ranged/` 폴더를 프로젝트에 복사.
2. 스크립트 리임포트 후 에러 없는지 확인.

---

## 2) 씬 구성(빠른 설정)

### A. 게임 오브젝트
- **Player (또는 발사 주체)**
  - 빈 자식 `Muzzle`(총구) 생성 → 발사 시작 위치.
  - `CF_RangedAttackController` 추가
    - **Muzzle**: 위 `Muzzle` 트랜스폼 할당
    - **Projectile Prefab**: 아래에서 만든 프리팹 지정
    - **Trajectory Preview**: (C)에서 만든 LineRenderer 오브젝트 연결
    - Speed / GravityScale / Min/Max Deg 설정

- **TrajectoryPreview (LineRenderer)**
  - 오브젝트 생성 후 `LineRenderer` + `CF_TrajectoryPreview` 추가
  - `LineRenderer` 설정
    - Material: 단색 Unlit
    - Width: 0.03~0.06 등 가느다란 값
    - Alignment: View
    - `Use World Space`: 체크
  - `CF_TrajectoryPreview`
    - Steps(샘플링 개수): 30~60 권장
    - TimeStep: 0.03~0.06
    - CollisionMask: 지형/벽/실드 레이어 포함
    - Normal/Blocked Gradient: 색상 지정

- **Projectile.prefab**
  - 빈 오브젝트에 `Rigidbody2D` + `Collider2D` + `CF_ProjectileDamage` 추가
  - `Rigidbody2D.gravityScale`는 컨트롤러에서 덮어씌움
  - `CF_ProjectileDamage.baseDamage` 기본 피해량 지정

### B. UI (Canvas)
- Canvas(Scale With Screen Size) 하위에 다음 생성:
  - **Angle Panel**
    - `Slider`(0~1), Handle/Fill은 자유 스타일
    - 좌/우 버튼(텍스트 `◀` / `▶`)
    - `CF_AngleGaugeUI` 추가 후 필드 연결:
      - AngleSlider, BtnLeft, BtnRight, Min/MaxDeg, StepDeg
  - **Damage Panel**
    - `Slider`(0~1), 초기 비활성 가능
    - `확정(Confirm) 버튼`
    - `CF_DamageGaugeUI` 추가 후 필드 연결:
      - Swing(Slider), Speed, Poor/Good/Perfect 구역, ConfirmButton
  - **Flow Panel**
    - `각도 선택` 버튼, `대미지 결정` 버튼
    - `CF_RangedAttackUI` 추가 후 필드 연결:
      - AngleGaugeUI, DamageGaugeUI, AngleConfirmButton, DamageStartButton, RangedAttackController

> **권장 배치**: 우하단에 Angle/Damage 패널을 겹치지 않게 배치. DamageStart 버튼은 각도 확정 전까지 `Interactable=false`.

---

## 3) 연결 흐름과 사용법
1. 각도 슬라이더/버튼을 조작하면 `CF_RangedAttackController.SetAngleDeg(deg)`이 호출되어 **궤도 프리뷰** 갱신.
2. `각도 선택` 클릭 → DamageStart 버튼 활성화.
3. `대미지 결정` 클릭 → **타이밍 게이지** 시작(`CF_DamageGaugeUI.StartGauge()`).
4. Confirm 버튼 클릭 시 게이지가 **정지**되며 배율(1.0/0.75/0.5)이 확정 → **즉시 발사**.
5. 발사 직후 프리뷰/게이지는 자동 숨김.

---

## 4) 인스펙터 체크리스트
- `CF_TrajectoryPreview.collisionMask`에 지형/벽 레이어 포함?
- LineRenderer Width/Material이 너무 두껍거나 투명하지 않은가?
- `CF_RangedAttackController.muzzle` 필드에 Muzzle 트랜스폼이 연결되어 있는가?
- `Projectile.prefab`에 Rigidbody2D/Collider2D가 붙어 있는가?
- UI의 각 Button/Slider 레퍼런스가 누락되지 않았는가?

---

## 5) 커스터마이즈 팁
- **각도 범위**: `CF_AngleGaugeUI`의 Min/MaxDeg, 컨트롤러의 Min/MaxDeg를 동일하게 유지.
- **게이지 난이도**: `CF_DamageGaugeUI.speed`(왕복 속도), 구역 벡터(poor/good/perfect)로 조정.
- **배율 단계 추가**: `CF_DamageGaugeUI.Lock()`에서 구간/배율/라벨을 원하는 만큼 확장.
- **바람/환경**: `CF_TrajectoryPreview.Draw` 계산식에 수평 가속을 추가해 외력을 반영 가능.
- **플랫폼 좌우 전환**: 캐릭터 `transform.localScale.x`의 부호로 발사 방향이 바뀌도록 구현되어 있음.

---

## 6) 간단 API 레퍼런스
- `CF_RangedAttackController.SetAngleDeg(float deg)` : 각도 변경 & 프리뷰 갱신
- `CF_RangedAttackController.BeginDamageGauge(CF_DamageGaugeUI gauge)` : 타이밍 게이지 시작 → 확정 시 자동 발사
- `CF_TrajectoryPreview.Draw(startPos, startVelocity, gravityScale)` : 외부 호출용 프리뷰
- `CF_DamageGaugeUI.onLocked(float multiplier, string tag)` : 게이지 확정 콜백(배율, 구간명)

---

## 7) 테스트 스텝(QA)
- 각도 5/45/80°에서 궤도가 매끄럽고 충돌 시 프리뷰가 중단되는지 확인
- 게이지 속도/구역을 변경해도 배율 계산이 일관적인지 확인
- 캐릭터가 좌/우 반전 시 발사 방향이 올바른지 확인
- Time Scale 변경 시 프리뷰와 실제 낙차 오차가 허용 범위인지 확인(steps/timeStep 조정)

---

## 8) 알려진 이슈 / 주의
- 프리뷰는 이상적인 포물선 기준이므로, 실제 충돌은 콜라이더 형태/연속 충돌 설정에 영향을 받습니다.
- 초저속/초고속 투사체는 `Linecast` 누락/과다 샘플링 가능성이 있습니다(steps/timeStep 조절).

---

## 라이선스
본 패키지의 코드 파일은 MIT License를 따릅니다. 상업적 사용/수정/배포 자유롭게 가능합니다.
