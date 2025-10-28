# NetworkTestScene 턴제 변환 설정 가이드

## 🎮 구현된 기능

### ✅ 완료된 기능
1. **15초 자동 턴 전환**: 각 플레이어는 15초 동안 조종 가능
2. **턴 타이머**: 화면에 남은 시간 표시
3. **턴 체크**: 자신의 턴일 때만 캐릭터 조종 가능
4. **카메라 자동 전환**: 현재 턴 플레이어의 시점으로 카메라 전환
5. **실시간 동기화**: 모든 플레이어가 같은 타이머 표시

---

## 📋 Scene 설정 단계

### 1️⃣ NetworkTestTurnManager 오브젝트 생성

**Hierarchy에서:**
```
[우클릭] → Create Empty
이름: "TurnManager"
```

**컴포넌트 추가:**
1. `Add Component` → `PhotonView`
2. `Add Component` → `NetworkTestTurnManager`

**NetworkTestTurnManager 설정:**
```
Turn Duration: 15 (15초)
Camera Offset: (0, 5, -8) 또는 원하는 값
Camera Transition Speed: 3
Turn Info Text: (선택사항, UI Text 연결)
Timer Text: (선택사항, UI Text 연결)
```

---

### 2️⃣ AllTestSceneManager 설정

**AllTestSceneManager 오브젝트 선택 후 Inspector:**
```
Use Temporary Character: ✅ 체크
Temporary Character Prefab: 캡슐 프리팹 할당
Use Turn Based Camera: ✅ 체크 ← 중요!
```

**"Use Turn Based Camera" 체크하면:**
- AllTestSceneManager의 카메라 제어 비활성화
- NetworkTestTurnManager가 카메라 제어

---

### 3️⃣ 캡슐 프리팹 확인

**Resources 폴더의 캡슐 프리팹:**
```
필수 컴포넌트:
✅ PhotonView
✅ NetworkRigidbodySync (Observed Component 등록)
✅ PlayerMovement3D
✅ Rigidbody (3D)
✅ Collider
```

**PlayerMovement3D가 자동으로 턴 체크를 수행합니다!**

---

## 🎬 작동 방식

### 게임 시작

```
1. 두 플레이어 접속
2. AllTestSceneManager가 캐릭터 스폰
3. NetworkTestTurnManager가 게임 시작
4. 랜덤으로 선공 결정
```

### 턴 진행

```
Player 1 턴 (15초):
├─ 0초: 턴 시작
│   ├─ 화면: "🎮 내 턴!" (초록색)
│   ├─ 카메라: Player 1 시점으로 전환
│   └─ Player 1만 방향키 입력 가능
│
├─ 1~14초: 이동 가능
│   ├─ Player 1: WASD로 이동
│   └─ Player 2: 화면만 봄 (조종 불가)
│
└─ 15초: 자동 턴 전환
    └─ Player 2 턴 시작

Player 2 턴 (15초):
├─ 0초: 턴 시작
│   ├─ 화면: "🎮 내 턴!" (초록색)
│   ├─ 카메라: Player 2 시점으로 전환
│   └─ Player 2만 방향키 입력 가능
│
└─ ... 반복
```

---

## 🎥 카메라 동작

### 카메라 전환 방식

```csharp
// 턴이 전환되면:
현재 턴 플레이어의 캐릭터 위치 + 오프셋
↓
부드럽게 이동 (Camera Transition Speed)
↓
캐릭터를 바라보도록 회전
```

**예시:**
```
Player 1 턴:
- 카메라 위치: Player 1 캐릭터 뒤쪽 (0, 5, -8)
- 바라보는 방향: Player 1 캐릭터

Player 2 턴:
- 카메라 위치: Player 2 캐릭터 뒤쪽 (0, 5, -8)
- 바라보는 방향: Player 2 캐릭터
```

---

## 🖥️ 화면 표시

### 내 턴일 때
```
━━━━━━━━━━━━━━━━━━━━
     🎮 내 턴!
   남은 시간: 12.5초
━━━━━━━━━━━━━━━━━━━━
[카메라: 내 캐릭터 시점]
[방향키 입력 가능]
```

### 상대방 턴일 때
```
━━━━━━━━━━━━━━━━━━━━━━
 ⏳ 상대방 턴 (Actor#2)
   남은 시간: 8.3초
━━━━━━━━━━━━━━━━━━━━━━
[카메라: 상대방 캐릭터 시점]
[방향키 입력 불가]
```

### 시간 부족 경고 (5초 이하)
```
━━━━━━━━━━━━━━━━━━━━
     🎮 내 턴!
   남은 시간: 3.2초 [빨간색]
━━━━━━━━━━━━━━━━━━━━
```

---

## 🔧 커스터마이징

### 턴 시간 변경

**TurnManager 오브젝트 선택 → Inspector:**
```
Turn Duration: 30 (30초로 변경)
```

### 카메라 각도 변경

**TurnManager 오브젝트 선택 → Inspector:**
```
Camera Offset: (0, 10, -15) (더 멀리)
Camera Offset: (3, 5, -8)   (오른쪽에서)
Camera Offset: (0, 15, 0)   (바로 위에서)
```

### 카메라 전환 속도 변경

**TurnManager 오브젝트 선택 → Inspector:**
```
Camera Transition Speed: 5 (빠르게)
Camera Transition Speed: 1 (느리게)
```

---

## 🎨 UI 추가 (선택사항)

### 턴 정보 텍스트 추가

1. **Canvas 생성**
```
Hierarchy [우클릭] → UI → Canvas
```

2. **Text 생성**
```
Canvas [우클릭] → UI → Text
이름: "TurnInfoText"
```

3. **Text 설정**
```
Font Size: 30
Alignment: Center, Top
Anchor: Top Center
Color: White
```

4. **TurnManager에 연결**
```
TurnManager 선택 → Inspector
Turn Info Text: [TurnInfoText 드래그]
```

### 타이머 텍스트 추가

```
Canvas [우클릭] → UI → Text
이름: "TimerText"
Font Size: 40
Alignment: Center, Middle
```

**TurnManager에 연결:**
```
Timer Text: [TimerText 드래그]
```

---

## 🐛 디버깅

### Console 로그 확인

**게임 시작 시:**
```
[TurnManager] 초기화 완료
[TurnManager] Actor#1 캐릭터 발견: PlayerCapsule(Clone)
[TurnManager] Actor#2 캐릭터 발견: PlayerCapsule(Clone)
[TurnManager] 총 2명의 플레이어 캐릭터 발견
[TurnManager] 게임 시작! 선공: Actor#1
[TurnManager] 🎮 내 턴!
```

**턴 전환 시:**
```
[TurnManager] ⏰ 턴 시간 종료! 자동으로 다음 턴으로 전환
[TurnManager] 턴 전환: Actor#1 → Actor#2
[TurnManager] ⏳ Actor#2의 턴
```

### 문제 해결

#### 1. 카메라가 움직이지 않음
```
체크 사항:
✅ AllTestSceneManager의 "Use Turn Based Camera" 체크
✅ TurnManager가 Scene에 존재
✅ Main Camera가 Scene에 존재
```

#### 2. 턴이 전환되지 않음
```
체크 사항:
✅ TurnManager에 PhotonView 존재
✅ PhotonNetwork 연결 상태 확인
✅ Console에서 에러 확인
```

#### 3. 조종이 안 됨
```
체크 사항:
✅ 내 턴인지 확인 (화면에 "🎮 내 턴!" 표시)
✅ PlayerMovement3D가 프리팹에 부착
✅ 캐릭터의 PhotonView.IsMine이 true인지 확인
```

#### 4. 두 플레이어 모두 조종 안 됨
```
체크 사항:
✅ NetworkTestTurnManager의 게임이 시작되었는지 확인
✅ Console에서 "게임 시작!" 로그 확인
✅ PhotonNetwork.CurrentRoom 연결 상태
```

---

## 📊 네트워크 동기화

### Photon 서버 시간 사용

```csharp
// 모든 클라이언트가 동일한 시간 기준 사용
double turnStartTime = PhotonNetwork.Time;

// 각 클라이언트에서 남은 시간 계산
double elapsed = PhotonNetwork.Time - turnStartTime;
float remaining = 15f - elapsed;

// 결과: 모든 플레이어가 같은 시간 표시
```

**장점:**
- ✅ 클라이언트 간 시간 차이 없음
- ✅ 동시에 턴 전환
- ✅ 타이머 동기화

---

## 🎯 테스트 시나리오

### 테스트 1: 기본 턴 전환
```
1. 두 클라이언트 실행
2. 같은 방 입장
3. 선공 플레이어 확인
4. 15초 대기
5. 자동으로 턴 전환 확인
```

### 테스트 2: 카메라 전환
```
1. 턴 전환 시 카메라 이동 확인
2. 부드럽게 전환되는지 확인
3. 올바른 캐릭터를 바라보는지 확인
```

### 테스트 3: 조종 권한
```
1. 내 턴: 방향키 입력 → 캐릭터 이동 ✅
2. 상대방 턴: 방향키 입력 → 아무 반응 없음 ✅
3. 턴 전환 후: 상대방이 이동 가능 ✅
```

### 테스트 4: 타이머 동기화
```
1. 두 클라이언트의 타이머 확인
2. 같은 시간 표시되는지 확인
3. 동시에 0초 도달하는지 확인
```

---

## 🚀 추가 기능 아이디어

### 1. 턴 스킵 버튼
```csharp
// UI 버튼 추가
public void OnSkipTurnButton() {
    if (NetworkTestTurnManager.Instance.IsMyTurn()) {
        // 즉시 턴 종료 RPC 호출
        photonView.RPC("RPC_EndTurn", RpcTarget.AllBuffered);
    }
}
```

### 2. 행동 제한
```csharp
// 턴당 이동 횟수 제한
private int movesThisTurn = 0;
private const int maxMovesPerTurn = 3;

void HandleMovement() {
    if (movesThisTurn >= maxMovesPerTurn) {
        Debug.Log("더 이상 이동할 수 없습니다!");
        return;
    }
    // 이동 처리...
    movesThisTurn++;
}
```

### 3. 턴 히스토리
```csharp
// 각 턴의 행동 기록
public class TurnAction {
    public int actorNumber;
    public Vector3 position;
    public float timestamp;
}

List<TurnAction> turnHistory = new List<TurnAction>();
```

---

## 📝 요약

### 필수 설정
1. ✅ TurnManager 오브젝트 생성 (PhotonView + NetworkTestTurnManager)
2. ✅ AllTestSceneManager의 "Use Turn Based Camera" 체크
3. ✅ 캡슐 프리팹에 PlayerMovement3D 부착

### 작동 확인
1. ✅ 15초마다 자동 턴 전환
2. ✅ 내 턴일 때만 조종 가능
3. ✅ 카메라 자동 전환
4. ✅ 타이머 동기화

### 커스터마이징
- Turn Duration: 턴 시간 변경
- Camera Offset: 카메라 위치 조정
- Camera Transition Speed: 전환 속도 조정

**이제 NetworkTestScene이 턴제 게임으로 작동합니다!** 🎮


