# 캐릭터 배치 시스템 가이드

## 📋 개요

InGame 씬에서 플레이어들이 자신의 캐릭터를 진영 내 5개 장소 중 하나에 배치하는 시스템입니다.
턴제 모바일 게임에 최적화된 UI/로직 분리 구조를 사용합니다.

---

## 🏗️ 아키텍처

### **UI와 로직 완전 분리 구조**

```
InGame 씬
│
├─ InGameManager (전체 게임 흐름 관리)
│   └─ 페이즈 전환: 배치 → 전투 → 결과
│
├─ InGamePlacementManager (배치 로직) 🧠
│   ├─ 진영 할당 (좌/우)
│   ├─ 타이머 관리 (15초)
│   ├─ 배치 유효성 검증
│   ├─ 자동 배치 (시간 초과 시)
│   └─ 네트워크 동기화 (Photon)
│
└─ InGamePlacementUI (배치 UI) 🎨
    ├─ 캐릭터 버튼 (2개)
    ├─ 배치 슬롯 버튼 (5개)
    ├─ 타이머 표시
    ├─ 진영 표시
    └─ 확정 버튼
```

---

## 📊 데이터 흐름

### **1. 씬 전환 후 초기화**

```
InGame 씬 로드
    ↓
InGameManager.Start()
    ↓
StartPlacementPhase()
    ↓
InGamePlacementManager.StartPlacementPhase()
    ↓
① LoadPlayerSelections()  // Room Properties에서 선택 정보 로드
② AssignTeamSides()        // 마스터가 진영 할당
③ 타이머 시작 (15초)
④ InGamePlacementUI.InitializePlacementUI()
```

### **2. 플레이어 입력 흐름**

```
플레이어 행동:
캐릭터 버튼 클릭
    ↓
InGamePlacementUI.캐릭터버튼이벤트
    ↓
InGamePlacementManager.HandleCharacterButtonClick(charId)
    ↓
currentSelectedCharacter = charId
    ↓
OnCharacterSelected 이벤트 발생
    ↓
InGamePlacementUI.UpdateCharacterSelection() // 버튼 하이라이트

---

배치 슬롯 클릭
    ↓
InGamePlacementUI.슬롯버튼이벤트
    ↓
InGamePlacementManager.HandlePlacementSlotClick(slotIndex)
    ↓
PlaceCharacter(charId, slotIndex)
    ↓
characterPlacements[charId] = slotIndex
    ↓
OnPlacementChanged 이벤트 발생
    ↓
InGamePlacementUI.UpdatePlacementDisplay()
    ├─ 체크마크 초록색 표시
    └─ 슬롯에 캐릭터 표시
```

### **3. 배치 확정 흐름**

```
모든 캐릭터 배치 완료
    ↓
OnConfirmationStateChanged(true) // 확정 버튼 활성화
    ↓
확정 버튼 클릭
    ↓
HandleConfirmPlacement()
    ↓
CompletePlacement(false)
    ↓
① SavePlacementToRoomProperties() // 네트워크 동기화
② OnPlacementCompleted 이벤트
    ↓
InGamePlacementUI.FinalizePlacementUI()
    ├─ 체크마크 노란색 변경
    ├─ 모든 버튼 비활성화
    └─ 배치 이펙트 숨김
```

### **4. 전투 페이즈 전환**

```
모든 플레이어 배치 완료
    ↓
InGamePlacementManager.CheckAllPlacementsDone()
    ↓
[MasterClient] StartBattlePhaseRPC() 전송
    ↓
SpawnCharactersAtPlacedPositions() // 실제 캐릭터 스폰
    ↓
InGameManager.OnPlacementPhaseCompleted()
    ↓
StartBattlePhase() // 전투 시작
```

---

## 🎮 게임 흐름

### **타임라인**

```
T=0초: 씬 전환, 진영 할당
    └─ "Team: LEFT" 또는 "Team: RIGHT" 표시

T=0~15초: 배치 페이즈
    ├─ 캐릭터 버튼 클릭 → 선택 (하이라이트)
    ├─ 배치 슬롯 클릭 → 배치 (초록 체크)
    ├─ 재배치 가능 (덮어쓰기)
    └─ 2개 모두 배치 → 확정 버튼 활성화

T=15초: 타이머 종료
    ├─ 미배치 캐릭터 자동 랜덤 배치
    └─ 자동 확정

확정 완료:
    ├─ 체크마크 초록→노란색
    ├─ 모든 버튼 비활성화
    └─ 상대 대기...

양측 모두 확정:
    ├─ RPC: StartBattlePhaseRPC()
    ├─ 배치 위치에 캐릭터 스폰
    └─ 전투 페이즈 시작!
```

---

## 🔧 Unity 설정 가이드

### **1. Hierarchy 구조**

```
InGame 씬
├─ InGameManager (빈 GameObject)
│   └─ InGameManager.cs
│
├─ PlacementSystem (빈 GameObject)
│   ├─ InGamePlacementManager.cs
│   │   └─ PhotonView 컴포넌트
│   └─ InGamePlacementUI.cs
│
├─ PlacementUI (Canvas)
│   ├─ PlacementPanel
│   │   ├─ TimerText (TMP_Text)
│   │   ├─ TeamSideText (TMP_Text)
│   │   │
│   │   ├─ CharacterButtons (빈 GameObject)
│   │   │   ├─ CharButton1 (Button)
│   │   │   │   └─ CheckImg1 (Image)
│   │   │   └─ CharButton2 (Button)
│   │   │       └─ CheckImg2 (Image)
│   │   │
│   │   ├─ PlacementSlots (빈 GameObject)
│   │   │   ├─ Slot1 (Button)
│   │   │   │   └─ Effect1 (Particle or Image)
│   │   │   ├─ Slot2 (Button)
│   │   │   ├─ Slot3 (Button)
│   │   │   ├─ Slot4 (Button)
│   │   │   └─ Slot5 (Button)
│   │   │
│   │   └─ ConfirmButton (Button)
│   │
│   └─ BattleUI (비활성, 추후 사용)
│
├─ PlacementPositions (빈 GameObject)
│   ├─ LeftTeam (빈 GameObject)
│   │   ├─ LeftSlot1 (빈 GameObject)
│   │   ├─ LeftSlot2
│   │   ├─ LeftSlot3
│   │   ├─ LeftSlot4
│   │   └─ LeftSlot5
│   │
│   └─ RightTeam (빈 GameObject)
│       ├─ RightSlot1
│       ├─ RightSlot2
│       ├─ RightSlot3
│       ├─ RightSlot4
│       └─ RightSlot5
│
└─ Camera, Lighting, etc.
```

### **2. Inspector 설정**

#### **A. InGameManager**

```
InGameManager.cs:
  └─ Placement Manager: PlacementSystem의 InGamePlacementManager 드래그
```

#### **B. InGamePlacementManager**

```
InGamePlacementManager.cs:
  ├─ Game Manager: InGameManager 드래그
  ├─ Placement UI: PlacementSystem의 InGamePlacementUI 드래그
  ├─ Placement Time Limit: 15
  ├─ Left Placement Slots (5개):
  │   ├─ [0]: LeftSlot1
  │   ├─ [1]: LeftSlot2
  │   ├─ [2]: LeftSlot3
  │   ├─ [3]: LeftSlot4
  │   └─ [4]: LeftSlot5
  └─ Right Placement Slots (5개):
      ├─ [0]: RightSlot1
      ├─ [1]: RightSlot2
      ├─ [2]: RightSlot3
      ├─ [3]: RightSlot4
      └─ [4]: RightSlot5

PhotonView:
  └─ Observed Components: 없음 (RPC 전용)
```

#### **C. InGamePlacementUI**

```
InGamePlacementUI.cs:
  ├─ Placement Manager: InGamePlacementManager 드래그
  ├─ Placement Panel: PlacementPanel 드래그
  ├─ Character Buttons (2개):
  │   ├─ [0]: CharButton1
  │   └─ [1]: CharButton2
  ├─ Character Checkmarks (2개):
  │   ├─ [0]: CheckImg1
  │   └─ [1]: CheckImg2
  ├─ Placement Slot Buttons (5개):
  │   ├─ [0]: Slot1
  │   ├─ [1]: Slot2
  │   ├─ [2]: Slot3
  │   ├─ [3]: Slot4
  │   └─ [4]: Slot5
  ├─ Placement Slot Effects (5개):
  │   ├─ [0]: Effect1
  │   ├─ [1]: Effect2
  │   ├─ [2]: Effect3
  │   ├─ [3]: Effect4
  │   └─ [4]: Effect5
  ├─ Confirm Button: ConfirmButton
  ├─ Timer Text: TimerText
  └─ Team Side Text: TeamSideText
```

---

## 💾 데이터 저장 구조

### **Room Custom Properties**

```csharp
// 캐릭터 선택 정보 (이전 씬에서 저장됨)
"CS1" → [2, 4]  // Actor#1이 캐릭터 2, 4 선택

// 진영 할당 (배치 페이즈에서 저장)
"TeamSide" (Player Property) → 0 (Left) 또는 1 (Right)

// 배치 정보 (배치 확정 시 저장)
"Placement1" → [2, 0, 4, 3]  // Actor#1: 캐릭터2→슬롯0, 캐릭터4→슬롯3
                              // [charId1, slotIdx1, charId2, slotIdx2, ...]
```

---

## 🎯 핵심 기능

### **1. 진영 할당**

```csharp
// 마스터 클라이언트가 자동 할당
// 방법: 마스터 = 왼쪽, 나머지 = 오른쪽
AssignTeamSidesAsMaster()
```

### **2. 캐릭터 선택 및 배치**

```csharp
// 선택
HandleCharacterButtonClick(charId)
  → currentSelectedCharacter = charId
  → 버튼 하이라이트

// 배치
HandlePlacementSlotClick(slotIndex)
  → PlaceCharacter(charId, slotIndex)
  → characterPlacements[charId] = slotIndex
  → 체크마크 초록색
```

### **3. 재배치**

```csharp
// 이미 배치된 슬롯에 다른 캐릭터 배치 시
// 기존 캐릭터 제거 → 새 캐릭터 배치
if (existingChar exists)
    characterPlacements.Remove(existingChar)
characterPlacements[newChar] = slotIndex
```

### **4. 자동 배치 (시간 초과)**

```csharp
AutoPlaceRemainingCharacters()
  ├─ 미배치 캐릭터 찾기
  ├─ 빈 슬롯 찾기
  └─ 랜덤 매칭
```

### **5. 배치 확정**

```csharp
CompletePlacement()
  ├─ SavePlacementToRoomProperties()
  ├─ OnPlacementCompleted 이벤트
  └─ UI 마무리 (노란색 체크, 버튼 비활성화)
```

---

## 📱 모바일 최적화

### **터치 입력 대응**

- 모든 버튼은 `Button` 컴포넌트 사용 (터치 자동 처리)
- 최소 버튼 크기: 60x60 픽셀 (터치 영역 확보)

### **UI 배치**

```
화면 상단: 타이머, 진영 표시
화면 중앙: 캐릭터 버튼 (2개, 가로 배치)
화면 하단: 배치 슬롯 (5개, 가로 배치)
화면 하단 우측: 확정 버튼
```

### **피드백**

- 버튼 클릭 시 스케일 변화 (1.0 → 1.1)
- 색상 변화 (선택, 배치, 확정 상태)
- 체크마크 애니메이션 (초록 → 노란색)

---

## 🔍 디버그 로그

### **초기화**

```
[InGame] InGame 씬 시작 (ActorNumber: 1)
[InGame] 배치 페이즈 시작
[Placement] 배치 페이즈 시작 (ActorNumber: 1)
[Placement] ========== 캐릭터 선택 정보 로드 ==========
[Placement] 내 캐릭터: [2, 4]
[MasterClient] 진영 할당 시작
[MasterClient] Actor#1 → Left 진영 할당
[MasterClient] Actor#2 → Right 진영 할당
[Placement] 내 진영 확정: Left
[PlacementUI] UI 초기화 시작 (캐릭터: [2, 4], 진영: Left)
```

### **배치 과정**

```
[Placement] 캐릭터 2 선택
[PlacementUI] 캐릭터 선택 상태 업데이트: 2
[Placement] 캐릭터 2를 슬롯 0에 배치
[PlacementUI] 배치 상태 업데이트: 1개 배치됨
[Placement] 캐릭터 4 선택
[Placement] 캐릭터 4를 슬롯 3에 배치
[PlacementUI] 배치 상태 업데이트: 2개 배치됨
[PlacementUI] 확정 버튼 상태: True
```

### **확정 및 전환**

```
[Placement] 사용자 확정으로 배치 완료
[Placement] 배치 정보 저장: Placement1 = [2, 0, 4, 3]
[PlacementUI] 배치 확정 UI 마무리
[MasterClient] 배치 완료 현황: 2/2
[MasterClient] 모든 플레이어 배치 완료! 전투 페이즈 시작 RPC 전송
[Placement] 배치 페이즈 종료, 전투 페이즈로 전환
[InGame] 배치 페이즈 완료, 전투 페이즈로 전환
[InGame] 전투 페이즈 시작
```

---

## ⚠️ 주의사항

### **1. PhotonView 필수**

```
InGamePlacementManager GameObject에 PhotonView 컴포넌트 필수!
RPC 통신을 위해 필요
```

### **2. 배치 위치 Transform**

```
leftPlacementSlots, rightPlacementSlots에
반드시 5개씩 Transform 할당 필요
```

### **3. UI 레퍼런스**

```
InGamePlacementUI의 모든 배열 (버튼, 이미지)을
Inspector에서 정확히 할당해야 함
```

### **4. 이벤트 구독/해제**

```
InGamePlacementUI.Awake()에서 이벤트 구독
InGamePlacementUI.OnDestroy()에서 이벤트 해제
→ 메모리 누수 방지
```

---

## 🚀 다음 단계 (TODO)

### **배치 페이즈 완성**

- [ ] 배치 슬롯 이펙트 추가 (파티클 또는 발광 이미지)
- [ ] 캐릭터 아이콘을 슬롯에 표시
- [ ] 배치 애니메이션 추가
- [ ] 사운드 이펙트 추가

### **전투 페이즈 구현**

- [ ] InGameBattleManager.cs 작성
- [ ] 턴 시스템 구현
- [ ] 속도 계산 및 턴 순서 결정
- [ ] 스킬/공격 시스템

### **캐릭터 스폰**

```csharp
// SpawnCharactersAtPlacedPositions() 구현
foreach (var kvp in characterPlacements)
{
    int characterId = kvp.Key;
    int slotIndex = kvp.Value;
    Vector3 pos = GetPlacementPosition(myTeamSide, slotIndex);

    // 실제 스폰
    PhotonNetwork.Instantiate($"Character_{characterId}", pos, Quaternion.identity);
}
```

---

**작성일**: 2025-10-11  
**버전**: 1.0  
**구조**: UI/로직 완전 분리  
**플랫폼**: Android (터치 최적화)

