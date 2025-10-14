# 카메라 설정 가이드

## 📸 개요

각 플레이어가 **자신의 진영만 보도록** 카메라를 자동으로 설정하는 시스템입니다.

---

## 🎯 동작 방식

### **기존 문제**

```
❌ 두 플레이어 모두 동일한 화면을 봄
┌─────────────────────┐
│ LEFT ← → RIGHT      │ ← 모두 이 화면을 봄
│ [슬롯들] [슬롯들]   │
└─────────────────────┘
```

### **해결 후**

```
✅ 각 플레이어가 자신의 진영만 봄

플레이어 1 (Left):        플레이어 2 (Right):
┌─────────────┐          ┌─────────────┐
│ LEFT 진영   │          │ RIGHT 진영  │
│ [내 슬롯들] │          │ [내 슬롯들] │
└─────────────┘          └─────────────┘
   ↑ 이 화면만 봄             ↑ 이 화면만 봄
```

---

## 🔧 Unity 설정

### **1. 카메라 위치 오브젝트 생성**

```
Hierarchy:
  ├─ CameraPositions (빈 GameObject)
  │   ├─ LeftCameraPos (빈 GameObject)
  │   │   └─ Position: (-10, 5, 0)
  │   │   └─ Rotation: (30, 90, 0)
  │   │
  │   └─ RightCameraPos (빈 GameObject)
  │       └─ Position: (10, 5, 0)
  │       └─ Rotation: (30, -90, 0)
```

#### **위치 설정 예시**

**왼쪽 진영 카메라 (LeftCameraPos)**:

- Position: X=-10, Y=5, Z=0
- Rotation: X=30, Y=90, Z=0
- 설명: 왼쪽에서 자기 진영을 바라봄

**오른쪽 진영 카메라 (RightCameraPos)**:

- Position: X=10, Y=5, Z=0
- Rotation: X=30, Y=-90, Z=0
- 설명: 오른쪽에서 자기 진영을 바라봄

---

### **2. InGamePlacementManager 설정**

Inspector에서 다음 필드 설정:

```
InGamePlacementManager:
  ├─ Camera Settings
  │   ├─ Left Camera Position: LeftCameraPos 드래그
  │   ├─ Right Camera Position: RightCameraPos 드래그
  │   └─ Main Camera: Main Camera 드래그 (비워두면 자동 탐색)
```

---

## 💻 코드 동작

### **자동 카메라 설정 흐름**

```csharp
StartPlacementPhase()
    ↓
AssignTeamSides()  // 진영 할당
    ↓
SetupCameraForTeam()  // 카메라 설정 ⭐
    ↓
Left 진영 → leftCameraPosition
Right 진영 → rightCameraPosition
```

### **SetupCameraForTeam() 로직**

```csharp
1. 메인 카메라 가져오기
   - mainCamera 필드 확인
   - 없으면 Camera.main 사용

2. 진영 확인
   - myTeamSide == Left → leftCameraPosition
   - myTeamSide == Right → rightCameraPosition

3. 카메라 위치/회전 적용
   - camera.position = targetPosition
   - camera.rotation = targetRotation

4. Transform이 없으면 기본값 사용
   - Left: (-10, 5, 0) / (30, 90, 0)
   - Right: (10, 5, 0) / (30, -90, 0)
```

---

## 🎮 시각적 설명

### **맵 레이아웃 (위에서 본 모습)**

```
     ┌─────────────────────────────┐
     │                             │
 Left│  [슬롯1]                   │Right
 진영│  [슬롯2]                   │진영
     │  [슬롯3]       맵 중앙     [슬롯3]
     │  [슬롯4]                   [슬롯4]
     │  [슬롯5]                   [슬롯5]
     │                             │
     └─────────────────────────────┘

카메라 1 (Left 플레이어):           카메라 2 (Right 플레이어):
     ↓                                    ↓
  (-10, 5, 0)                         (10, 5, 0)
  자기 진영만 봄                      자기 진영만 봄
```

---

## 📊 카메라 각도 예시

### **왼쪽 진영 플레이어 화면**

```
     카메라
      ↓
   ╱─────╲
  ╱       ╲
 ╱  LEFT  ╲
╱  [슬롯들] ╲
─────────────
자기 진영 배치 위치만 보임
```

### **오른쪽 진영 플레이어 화면**

```
           카메라
            ↓
         ╱─────╲
        ╱       ╲
       ╱ RIGHT  ╲
      ╱ [슬롯들] ╲
     ─────────────
     자기 진영 배치 위치만 보임
```

---

## 🔍 테스트 방법

### **1. 에디터에서 테스트**

```
1. InGame 씬 실행
2. Console 확인:
   [Placement] 카메라 설정 완료: Left 진영 (위치: ...)
3. Scene 뷰에서 카메라 위치 확인
4. Game 뷰에서 화면 확인
```

### **2. 멀티플레이어 테스트**

```
1. 빌드 2개 실행 (또는 ParrelSync 사용)
2. 플레이어 1: Left 진영 → 왼쪽 화면
3. 플레이어 2: Right 진영 → 오른쪽 화면
4. 각자 다른 화면을 보는지 확인
```

---

## ⚙️ 커스터마이징

### **카메라 위치 조정**

Unity Scene 뷰에서 `LeftCameraPos`, `RightCameraPos` 위치를 이동하여 원하는 각도 설정:

```
1. Scene 뷰에서 카메라 위치 오브젝트 선택
2. 위치 조정 (W키 또는 Move Tool)
3. 회전 조정 (E키 또는 Rotate Tool)
4. Game 뷰에서 결과 확인
5. 만족스러우면 저장
```

### **카메라 높이 조정**

```csharp
// 더 높은 시점
Position: Y = 8

// 더 낮은 시점
Position: Y = 3

// 더 가까운 시점
Position: X = ±5

// 더 먼 시점
Position: X = ±15
```

### **카메라 각도 조정**

```csharp
// 더 위에서 내려다봄
Rotation: X = 45

// 더 수평으로
Rotation: X = 15

// 약간 측면
Rotation: Y = 90 ± 15
```

---

## 🎨 추천 카메라 설정

### **1. 탑다운 뷰 (위에서 내려다보기)**

```
Position: (-8, 10, 0)
Rotation: (60, 90, 0)
특징: 전체 배치 위치가 한눈에 보임
```

### **2. 측면 뷰 (옆에서 바라보기)**

```
Position: (-12, 5, 0)
Rotation: (30, 90, 0)
특징: 캐릭터가 잘 보임
```

### **3. 대각선 뷰 (대각선에서)**

```
Position: (-10, 6, -5)
Rotation: (35, 70, 0)
특징: 입체적으로 보임
```

---

## ⚠️ 주의사항

### **1. Transform 할당 필수**

```
Inspector에서 반드시 할당:
- Left Camera Position
- Right Camera Position
```

→ 할당하지 않으면 기본 위치 사용 (경고 로그 출력)

### **2. 카메라는 배치 페이즈에서만 이동**

```
배치 페이즈: 각 진영별 카메라
전투 페이즈: 전체 맵을 보는 카메라로 변경 (추후 구현)
```

### **3. UI는 Screen Space - Camera**

```
Canvas의 Render Mode를 "Screen Space - Camera"로 설정하면
카메라 이동과 무관하게 UI가 고정됨
```

---

## 🐛 문제 해결

### **카메라가 이동하지 않음**

```
1. Console 확인:
   [Placement] 카메라 설정 완료: ... 로그가 있는가?
2. Inspector 확인:
   Left/Right Camera Position이 할당되었는가?
3. 카메라 위치 오브젝트 확인:
   Scene 뷰에서 위치가 올바른가?
```

### **양 플레이어가 같은 화면을 봄**

```
원인: 카메라 설정이 실행되지 않음
해결:
1. StartPlacementPhase()가 호출되는지 확인
2. 진영 할당이 완료되었는지 확인
3. SetupCameraForTeam()이 실행되는지 확인
```

### **카메라 각도가 이상함**

```
해결:
1. Scene 뷰에서 카메라 위치 오브젝트 조정
2. 또는 GetDefaultCameraPosition/Rotation 코드 수정
```

---

## 📚 추가 고려사항

### **전투 페이즈 카메라**

배치 완료 후 전투 시작 시:

```csharp
// 전투 시작 시 전체 맵을 보는 카메라로 전환
public void SetBattleCamera()
{
    mainCamera.transform.position = new Vector3(0, 15, 0);
    mainCamera.transform.rotation = Quaternion.Euler(60, 0, 0);
}
```

### **부드러운 카메라 전환**

```csharp
// 부드럽게 이동
StartCoroutine(SmoothCameraTransition(targetPos, targetRot, 1.0f));

IEnumerator SmoothCameraTransition(Vector3 targetPos, Quaternion targetRot, float duration)
{
    float elapsed = 0f;
    Vector3 startPos = mainCamera.transform.position;
    Quaternion startRot = mainCamera.transform.rotation;

    while (elapsed < duration)
    {
        elapsed += Time.deltaTime;
        float t = elapsed / duration;

        mainCamera.transform.position = Vector3.Lerp(startPos, targetPos, t);
        mainCamera.transform.rotation = Quaternion.Lerp(startRot, targetRot, t);

        yield return null;
    }

    mainCamera.transform.position = targetPos;
    mainCamera.transform.rotation = targetRot;
}
```

---

**작성일**: 2025-10-11  
**버전**: 1.0  
**구현 상태**: ✅ 완료

