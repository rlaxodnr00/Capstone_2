# 드래그 앤 드롭 배치 시스템 가이드

## 📋 개요

모바일 터치에 최적화된 **드래그 앤 드롭 방식**의 캐릭터 배치 시스템입니다.
직관적인 조작과 뛰어난 사용자 경험을 제공합니다.

---

## 🎯 핵심 기능

### **1. 초기 랜덤 배치**

```
시작 시 5개 슬롯 중 2곳에 캐릭터가 랜덤 배치됨
┌─────────────────────┐
│ [캐릭터1] (초록)    │ ← 랜덤 배치
│ [빈 공간] (하얀)    │
│ [캐릭터2] (초록)    │ ← 랜덤 배치
│ [빈 공간] (하얀)    │
│ [빈 공간] (하얀)    │
└─────────────────────┘
```

### **2. 길게 누르기 + 드래그**

```
캐릭터를 길게 누르면 드래그 가능
↓
손가락 따라 캐릭터 이동
↓
다른 슬롯 근처에 가면 노란색으로 표시 (배치 가능)
```

### **3. 배치 장소 색상 시스템**

- **하얀색**: 비어있음
- **초록색**: 캐릭터 배치됨
- **노란색**: 배치 가능 (드래그 중)

### **4. 위치 교환**

```
이미 캐릭터가 있는 슬롯에 드롭 시:
[캐릭터A] + [캐릭터B 드래그]
    ↓
위치 교환
    ↓
[캐릭터B] ... [캐릭터A]
```

### **5. 자동 복귀**

```
빈 공간에 드롭 시:
↓
원래 위치로 자동 복귀
```

### **6. 확정 버튼**

```
처음부터 활성화 (모든 캐릭터가 이미 배치됨)
클릭 시: 드래그 불가 + 배치 확정
```

### **7. 타이머 종료**

```
15초 후 자동으로 현재 위치로 확정
```

---

## 🏗️ 파일 구조

### **3개의 핵심 스크립트**

```
1. DraggableCharacter.cs (캐릭터 오브젝트)
   ├─ 드래그 이벤트 처리
   ├─ 터치 입력 감지
   └─ 원위치 기억

2. PlacementSlot.cs (배치 슬롯)
   ├─ 상태 관리 (Empty/Occupied/Hover)
   ├─ 색상 변경
   └─ 캐릭터 할당/교환

3. InGamePlacementManager_DragDrop.cs (로직)
   ├─ 초기 랜덤 배치
   ├─ 드래그 중 슬롯 하이라이트
   ├─ 배치/교환 로직
   └─ 확정 처리
```

---

## 🎮 동작 흐름

### **1. 초기화**

```
StartPlacementPhase()
    ↓
LoadPlayerSelections() // 선택 정보
    ↓
AssignTeamSides() // 진영 할당
    ↓
SetupCameraForTeam() // 카메라 설정
    ↓
SpawnCharacterUIAndRandomPlace() // 랜덤 배치 ⭐
    ├─ 5개 슬롯 중 랜덤하게 2개 선택
    ├─ 캐릭터 UI 생성
    └─ 슬롯에 배치
    ↓
SetupConfirmButton() // 확정 버튼 활성화
```

### **2. 드래그 & 드롭**

```
사용자 행동:
캐릭터를 0.5초 이상 터치
    ↓
OnBeginDrag() 발생
    ├─ 캐릭터가 Canvas 최상위로 이동
    ├─ 원래 슬롯에서 제거
    └─ 드래그 상태로 전환
    ↓
OnDrag() 발생 (터치 위치 추적)
    ├─ 캐릭터가 손가락 따라 이동
    └─ UpdateNearestSlotHighlight()
        └─ 가까운 슬롯을 노란색으로 표시
    ↓
OnEndDrag() 발생 (손을 뗌)
    ├─ 가장 가까운 슬롯 찾기
    ├─ 거리 체크 (100px 이내?)
    │   Yes → HandleCharacterDrop()
    │   │       ├─ 빈 슬롯: 배치
    │   │       └─ 차있는 슬롯: 교환
    │   No → 원위치 복귀
    └─ 모든 호버 상태 해제
```

### **3. 배치 확정**

```
확정 버튼 클릭 또는 타이머 종료
    ↓
CompletePlacement()
    ├─ 모든 캐릭터 드래그 비활성화
    ├─ 확정 버튼 비활성화
    ├─ 모든 슬롯 초록색으로
    ├─ SavePlacementToRoomProperties()
    └─ OnPlacementCompleted 이벤트
    ↓
CheckAllPlacementsDone()
    ├─ 모든 플레이어 확정 체크
    └─ 전부 완료 시 전투 페이즈로
```

---

## 🔧 Unity 설정

### **1. Hierarchy 구조**

```
InGame 씬
├─ InGameManager
│   └─ InGameManager.cs
│
├─ PlacementSystem
│   ├─ InGamePlacementManager_DragDrop.cs
│   └─ PhotonView
│
├─ PlacementCanvas (Canvas) ⭐ 중요
│   ├─ Render Mode: Screen Space - Overlay
│   ├─ 또는 Screen Space - Camera (권장)
│   │
│   ├─ PlacementPanel
│   │   ├─ TimerText (TMP)
│   │   ├─ TeamSideText (TMP)
│   │   ├─ ConfirmButton (Button)
│   │   │
│   │   └─ SlotsContainer
│   │       ├─ Slot1 (Image + PlacementSlot.cs)
│   │       ├─ Slot2 (Image + PlacementSlot.cs)
│   │       ├─ Slot3 (Image + PlacementSlot.cs)
│   │       ├─ Slot4 (Image + PlacementSlot.cs)
│   │       └─ Slot5 (Image + PlacementSlot.cs)
│
├─ Prefabs 폴더
│   └─ CharacterUI (프리팹) ⭐
│       ├─ Image (캐릭터 아이콘)
│       └─ DraggableCharacter.cs
│
├─ CameraPositions
│   ├─ LeftCameraPos
│   └─ RightCameraPos
│
└─ PlacementPositions (3D World)
    ├─ LeftPositions (5개)
    └─ RightPositions (5개)
```

### **2. CharacterUI 프리팹 생성**

```
1. Hierarchy에서 빈 GameObject 생성
2. Image 컴포넌트 추가
   - Rect Transform: Width=100, Height=100
3. DraggableCharacter.cs 스크립트 추가
4. Prefab 폴더로 드래그하여 프리팹 생성
5. 이름: "CharacterUI"
```

### **3. PlacementSlot 설정**

```
각 Slot1~5에:
1. Image 컴포넌트 (배경)
   - Color: White (하얀색)
   - Size: 120x120
2. PlacementSlot.cs 스크립트 추가
3. Inspector 설정:
   - Background Image: Image 컴포넌트 드래그
   - Empty Color: White
   - Occupied Color: Green
   - Hover Color: Yellow
```

### **4. InGamePlacementManager_DragDrop Inspector**

```
Inspector 설정:
├─ Game Manager: InGameManager 드래그
├─ Placement Canvas: PlacementCanvas 드래그
├─ Placement Time Limit: 15
├─ Character Prefab: CharacterUI 프리팹 드래그 ⭐
├─ Placement Slots (5개): Slot1~5 드래그
├─ Left/Right Placement Positions (각 5개)
├─ Left/Right Camera Position
├─ Confirm Button: ConfirmButton 드래그
├─ Timer Text: TimerText 드래그
└─ Team Side Text: TeamSideText 드래그
```

---

## 📱 모바일 터치 최적화

### **터치 입력 설정**

```csharp
// DraggableCharacter.cs에 구현됨

길게 누르기 임계값: 0.5초
└─ 0.5초 이상 터치 시 드래그 가능

드래그 거리 임계값: 10픽셀
└─ 10픽셀 이상 이동 시 드래그 시작

드롭 거리 임계값: 100픽셀
└─ 슬롯에서 100픽셀 이내에 드롭 시 배치
```

### **터치 피드백**

```
1. 터치 시작: 캐릭터 하이라이트
2. 드래그 시작: 캐릭터가 손가락 따라 이동
3. 슬롯 근처: 슬롯이 노란색으로 변경
4. 드롭: 캐릭터가 슬롯에 스냅
5. 취소: 원위치로 부드럽게 복귀
```

---

## 🎨 시각적 피드백

### **슬롯 색상 변화**

```
초기 상태:
┌──────────┐
│          │ 하얀색 (Empty)
└──────────┘

캐릭터 배치:
┌──────────┐
│ [캐릭터] │ 초록색 (Occupied)
└──────────┘

드래그 중 (근처):
┌──────────┐
│          │ 노란색 (Hover)
└──────────┘
```

### **확정 후**

```
모든 슬롯이 초록색으로 고정
드래그 불가능
```

---

## 🔍 디버그 로그

### **초기화**

```
[Placement] 배치 페이즈 시작 (ActorNumber: 1)
[Placement] 내 캐릭터: [2, 4]
[Placement] 내 진영: Left
[Placement] 카메라 설정 완료: Left 진영
[Placement] 랜덤 배치 슬롯: [1, 3]
[Placement] 캐릭터 2를 슬롯 1에 초기 배치
[Placement] 캐릭터 4를 슬롯 3에 초기 배치
[Placement] 확정 버튼 활성화
```

### **드래그 & 드롭**

```
[Drag] 캐릭터 2 터치 시작
[Drag] 캐릭터 2 드래그 시작
[Placement] 캐릭터 2 드래그 시작
[Slot] 슬롯 1 상태 변경: Empty
[Slot] 슬롯 4 상태 변경: Hover (근처)
[Drag] 캐릭터 2 드래그 종료
[Placement] 캐릭터 2를 슬롯 4에 배치
[Slot] 슬롯 4에 캐릭터 2 할당
[Slot] 슬롯 4 상태 변경: Occupied
```

### **위치 교환**

```
[Placement] 캐릭터 2와 4 위치 교환
[Slot] 슬롯 3에서 캐릭터 교환: 4 → 2
```

### **확정**

```
[Placement] 확정 버튼 클릭
[Placement] 배치 확정
[Placement] 배치 정보 저장: Placement1 = [2, 4, 4, 2]
[MasterClient] 배치 완료 현황: 2/2
[MasterClient] 모든 플레이어 배치 완료! 전투 페이즈 시작
```

---

## ⚙️ 커스터마이징

### **길게 누르기 시간 조정**

```csharp
// DraggableCharacter.cs
public float longPressThreshold = 0.5f; // 0.3 ~ 1.0 초 권장
```

### **드롭 거리 조정**

```csharp
// InGamePlacementManager_DragDrop.cs
private bool IsWithinDropDistance(...)
{
    float threshold = 100f; // 50 ~ 200 픽셀 권장
    // ...
}
```

### **색상 변경**

```
Inspector에서 PlacementSlot 컴포넌트:
- Empty Color: 원하는 색상
- Occupied Color: 원하는 색상
- Hover Color: 원하는 색상
```

---

## 🆚 기존 방식과 비교

| 항목              | 기존 (버튼 클릭)        | 새 방식 (드래그)     |
| ----------------- | ----------------------- | -------------------- |
| **조작 방식**     | 캐릭터 버튼 → 슬롯 버튼 | 캐릭터 드래그 → 슬롯 |
| **직관성**        | 중간 (2단계)            | 높음 (1단계)         |
| **모바일 적합**   | 보통                    | 매우 높음            |
| **재미**          | 보통                    | 높음                 |
| **시각적 피드백** | 체크마크만              | 실시간 색상 변화     |
| **초기 배치**     | 없음 (수동)             | 랜덤 자동 배치       |
| **위치 교환**     | 불가능                  | 가능                 |

---

## ⚠️ 주의사항

### **1. EventSystem 필수**

```
Hierarchy에 EventSystem이 있어야 터치 이벤트 작동
없으면 자동 생성됨
```

### **2. Canvas 설정**

```
PlacementCanvas:
- Render Mode: Screen Space - Camera (권장)
- Render Camera: Main Camera 할당
- Plane Distance: 10
```

### **3. CharacterUI 프리팹**

```
프리팹에 반드시 포함:
- RectTransform
- Image (아이콘)
- DraggableCharacter.cs
```

### **4. 슬롯 배치**

```
슬롯들은 세로로 배치 권장:
┌─────┐
│Slot1│
│Slot2│
│Slot3│
│Slot4│
│Slot5│
└─────┘
```

---

## 🐛 문제 해결

### **드래그가 안 됨**

```
1. EventSystem 확인
2. Canvas에 GraphicRaycaster 확인
3. DraggableCharacter.canvas 할당 확인
4. Console에서 "터치 시작" 로그 확인
```

### **슬롯 색상이 안 변함**

```
1. PlacementSlot.backgroundImage 할당 확인
2. Image 컴포넌트 Color 확인
3. Console에서 "상태 변경" 로그 확인
```

### **배치가 안 됨**

```
1. IsWithinDropDistance 거리 임계값 확인 (100 → 200으로 증가)
2. 슬롯 위치가 캐릭터 위치와 너무 멀지 않은지 확인
```

### **캐릭터가 원위치 복귀 안 됨**

```
1. originalPosition이 제대로 저장되는지 확인
2. ReturnToOriginalPosition() 호출 확인
```

---

## 🚀 추가 기능 아이디어

### **1. 부드러운 애니메이션**

```csharp
// 드롭 시 부드럽게 이동
StartCoroutine(SmoothMove(character, targetPosition, 0.2f));
```

### **2. 사운드 효과**

```csharp
OnBeginDrag: "pickup" 사운드
OnEndDrag: "drop" 사운드
교환: "swap" 사운드
```

### **3. 파티클 효과**

```
드롭 시 작은 파티클 효과
슬롯 호버 시 발광 효과
```

### **4. 진동 피드백**

```csharp
// 모바일에서 햅틱 피드백
Handheld.Vibrate();
```

---

## 📚 참고 자료

- Unity EventSystem: https://docs.unity3d.com/Manual/EventSystem.html
- IBeginDragHandler: https://docs.unity3d.com/ScriptReference/EventSystems.IBeginDragHandler.html
- RectTransform: https://docs.unity3d.com/Manual/class-RectTransform.html

---

**작성일**: 2025-10-11  
**버전**: 1.0  
**구현 상태**: ✅ 완료  
**플랫폼**: 모바일 (터치 최적화)
