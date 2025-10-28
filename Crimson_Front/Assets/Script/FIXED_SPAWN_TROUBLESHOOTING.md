# 고정 스폰 지점 문제 해결

## 문제 진단

### 증상

- 한 명은 정상 서 있음
- 한 명은 바닥을 통과해서 계속 떨어짐

### 원인 분석

#### 1. 바닥이 없거나 스폰 위치가 문제

**확인:**

```
Scene View에서 확인:
- AllTestScene에 바닥/지면 GameObject가 있는가?
- 바닥에 Collider2D가 있는가?
- 스폰 지점의 Y 위치는?
```

**해결:**

1. Hierarchy → Create Empty → "Ground"
2. Transform: Position (0, -3, 0), Scale (20, 1, 1)
3. Add Component → BoxCollider2D
4. 또는 Plane/Quad 생성 + Collider2D 추가

#### 2. Rigidbody2D 설정 문제

**확인:**

```
Console 로그 확인:
[AllTestScene] Rigidbody2D: 있음
  BodyType: Dynamic, GravityScale: 1
```

**문제될 수 있는 설정:**

- BodyType이 **Kinematic**이면 떨어지지 않음
- GravityScale이 0이면 떨어지지 않음
- Constraint가 Z 회전 제한되어야 함

#### 3. 레이어 충돌 문제

**확인:**

```
Character Layer와 Ground Layer가 충돌하는가?
```

**해결:**

1. Character → Layer: "Default" 또는 "Player"
2. Ground → Layer: "Default" 또는 "Ground"
3. Edit → Project Settings → Physics 2D
4. Layer Collision Matrix 확인

---

## 스폰 지점 디버그

### Console 로그 분석

**정상:**

```
[AllTestScene] Actor#1 캐릭터 스폰 시작
[AllTestScene] 고정 스폰 지점 사용: (-5, 0, 0)
[AllTestScene] ✓ 내 캐릭터 스폰 완료
```

**문제:**

```
[AllTestScene] 스폰 지점이 설정되지 않음. 동적 위치 사용: (-5, 0, 0)
```

→ Inspector에서 Spawn Points 미할당

---

## 해결 방법

### 1. 바닥 만들기 (가장 중요!)

**방법 A: 빈 GameObject 사용**

```
1. Hierarchy → Create Empty
2. 이름: "Ground"
3. Transform:
   - Position: (0, -3, 0)
   - Scale: (20, 1, 1)
4. Add Component → BoxCollider2D
```

**방법 B: Plane 사용**

```
1. Hierarchy → 3D Object → Plane
2. 이름: "Ground"
3. Transform: Scale (20, 1, 1)
4. Transform: Position (0, -3, 0)
5. Rotation: (90, 0, 0) - Y축 위로
6. Add Component → BoxCollider2D (이미 있음)
```

### 2. 스폰 지점 위치 조정

**Y 위치를 바닥 위로:**

```
SpawnPoint_Player1: (-5, 0, 0)  → 바닥(Y=-3)에서 3유닛 위
SpawnPoint_Player2: (5, 0, 0)   → 바닥에서 3유닛 위
```

**안전한 높이:**

```
SpawnPoint_Player1: (-5, 1, 0)  // 더 안전하게
SpawnPoint_Player2: (5, 1, 0)
```

### 3. Rigidbody2D 설정 확인

**임시 프리팹에:**

```
Rigidbody2D:
  BodyType: Dynamic
  GravityScale: 1
  Constraints: Freeze Rotation Z
```

---

## 예상 문제와 해결

### 문제 1: 바닥이 없음

**증상:** 둘 다 떨어짐

**해결:**

```
Scene에 Ground GameObject 생성
+ BoxCollider2D 추가
```

### 문제 2: 한 곳만 떨어짐

**증상:** Actor#1은 서 있음, Actor#2는 떨어짐

**원인 가능성:**

- SpawnPoint_Player2의 Y가 0이하
- 바닥이 한쪽만 있음

**해결:**

1. Scene View에서 스폰 위치 확인
2. 두 위치 모두 바닥 위인지 확인
3. Y 값을 조정 (0 → 1)

### 문제 3: 캐릭터가 안 보임

**원인:** 스폰 위치가 카메라 밖

**해결:**

1. Console에서 스폰 위치 확인
2. Scene View에서 해당 위치로 이동
3. 카메라 위치 조정

---

## 추천 설정

### Scene 구조

```
AllTestScene
├── Ground (Plane)
│   └── BoxCollider2D
│
├── SpawnPoint_Player1 (Empty GameObject)
│   └── Transform: (-5, 1, 0)
│
├── SpawnPoint_Player2 (Empty GameObject)
│   └── Transform: (5, 1, 0)
│
└── Main Camera
    └── Position: (0, 5, -10)
```

### 프리팹 설정

```
임시 캐릭터 프리팹:
├── PhotonView (필수)
├── Rigidbody2D:
│   BodyType: Dynamic
│   GravityScale: 1
│   Constraints: Freeze Rotation Z
├── Collider2D (Capsule 또는 Box)
└── CharacterController2D 스크립트
```

### Physics 2D 설정

```
Edit → Project Settings → Physics 2D
  Gravity: Y = -9.8 (또는 원하는 값)
  Layer Collision Matrix: Default ↔ Default 활성화
```

---

## 디버그 체크리스트

- [ ] Scene에 바닥(Ground) GameObject가 있음
- [ ] 바닥에 Collider2D가 있음
- [ ] 바닥의 Y 위치: -3 이하
- [ ] 스폰 지점의 Y 위치: 0 이상 (안전: 1)
- [ ] 프리팹에 Rigidbody2D 있음
- [ ] Rigidbody2D의 BodyType: Dynamic
- [ ] GravityScale: 1
- [ ] Console에서 스폰 위치 확인됨
- [ ] 두 스폰 지점 모두 Inspector에 연결됨

---

## 빠른 테스트

### 1분 해결법

```
1. Hierarchy → Create → 3D Object → Plane
2. 이름: "Ground"
3. Transform: Position (0, -3, 0), Scale (20, 1, 1), Rotation (90, 0, 0)
4. Add Component → BoxCollider2D
5. 스폰 지점 Y 위치를 1로 조정:
   - SpawnPoint_Player1: (-5, 1, 0)
   - SpawnPoint_Player2: (5, 1, 0)
```

이렇게 하면 안정적으로 서 있을 것입니다!

