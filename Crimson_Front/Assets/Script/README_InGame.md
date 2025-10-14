# InGame 씬 전환 시스템 가이드

## 📋 개요

캐릭터 선택 완료 후 InGame 씬으로 전환하여 게임을 시작하는 시스템입니다.

---

## 🎯 데이터 흐름

```
GameSceneManager (캐릭터 선택 씬)
  ↓
[모든 플레이어 선택 완료]
  ↓
Room Custom Properties에 저장:
  - Key: "CS{ActorNumber}"
  - Value: int[] (선택한 캐릭터 ID 배열)
  ↓
StartMapSetupRPC() 호출
  ↓
PhotonNetwork.LoadLevel("InGame")
  ↓
InGameManager (InGame 씬)
  ↓
Room Custom Properties에서 선택 정보 읽기
  ↓
각 플레이어가 자신의 캐릭터 스폰
  ↓
StartGameRPC() → 게임 시작!
```

---

## 📁 파일 구조

### 1. GameSceneManager.cs (수정됨)

**위치**: 캐릭터 선택 씬  
**역할**:

- 캐릭터 선택 관리
- 선택 정보를 Room Custom Properties에 저장
- 모든 플레이어 선택 완료 시 InGame 씬으로 전환

**핵심 메서드**:

```csharp
// 선택 확정 시 Room Properties에 저장
CompleteCharacterSelection(bool isTimeout)

// 모든 플레이어 선택 완료 시 호출
StartMapSetupRPC()
  - LogFinalSelectionInfo()  // 선택 정보 로깅
  - PhotonNetwork.LoadLevel("InGame")  // 씬 전환
```

### 2. InGameManager.cs (신규 생성)

**위치**: InGame 씬  
**역할**:

- Room Custom Properties에서 선택 정보 읽기
- 캐릭터 스폰
- 게임 시작 관리

**핵심 메서드**:

```csharp
// 씬 시작 시 자동 실행 순서
Start()
  ↓
LoadPlayerSelections()     // 1. 선택 정보 로드
  ↓
SpawnMyCharacters()        // 2. 내 캐릭터 스폰
  ↓
WaitForAllPlayersReady()   // 3. 모두 준비 대기
  ↓
StartGameRPC()             // 4. 게임 시작
```

---

## 🔧 Unity 설정 가이드

### 1. InGame 씬 생성

1. **File → New Scene** 클릭
2. 씬 이름: `InGame`
3. **File → Save As** → `Assets/Scenes/InGame.unity`

### 2. Build Settings에 씬 추가

1. **File → Build Settings**
2. **Add Open Scenes** 버튼 클릭
3. 또는 `Scenes` 폴더에서 `InGame.unity`를 드래그하여 추가
4. 씬 순서 확인:
   - 0: MainMenu
   - 1: GameScene (캐릭터 선택)
   - 2: InGame (게임 플레이)

### 3. InGame 씬 구성

#### A. 빈 GameObject 생성 및 InGameManager 추가

```
Hierarchy:
  - InGameManager (빈 GameObject)
    └─ InGameManager.cs 스크립트 추가
```

#### B. 스폰 포인트 설정 (선택사항)

```
Hierarchy:
  - SpawnPoints (빈 GameObject)
    ├─ SpawnPoint1 (빈 GameObject)
    ├─ SpawnPoint2 (빈 GameObject)
    ├─ SpawnPoint3 (빈 GameObject)
    └─ SpawnPoint4 (빈 GameObject)
```

Inspector에서 `InGameManager` 설정:

- **Spawn Points**: SpawnPoint1~4를 드래그하여 배열에 할당

#### C. 캐릭터 프리팹 설정

1. 캐릭터 프리팹 5개를 `Resources` 폴더에 배치

   - 경로: `Assets/Resources/Character_1.prefab`
   - 경로: `Assets/Resources/Character_2.prefab`
   - 경로: `Assets/Resources/Character_3.prefab`
   - 경로: `Assets/Resources/Character_4.prefab`
   - 경로: `Assets/Resources/Character_5.prefab`

2. 각 프리팹에 `PhotonView` 컴포넌트 추가 필수!

3. Inspector에서 `InGameManager` 설정:
   - **Character Prefabs**: 5개 프리팹을 순서대로 할당

### 4. PhotonView 추가

`InGameManager` GameObject에 `PhotonView` 컴포넌트 추가:

- **Observed Components**: 없음 (RPC 전용)

---

## 💾 데이터 저장 구조

### Room Custom Properties

```csharp
Key: "CS" + ActorNumber
Value: int[] (선택한 캐릭터 ID)

예시:
"CS1" → [2, 4]  // Actor#1이 캐릭터 2, 4 선택
"CS2" → [1, 3]  // Actor#2가 캐릭터 1, 3 선택
```

### InGame 씬에서 읽기

```csharp
// 특정 플레이어의 선택 정보 가져오기
string key = "CS" + actorNumber;
int[] selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];

// 또는 InGameManager의 메서드 사용
int[] mySelection = inGameManager.GetMySelection();
int[] otherSelection = inGameManager.GetPlayerSelection(otherActorNumber);
```

---

## 🎮 게임 흐름 예시

### 시나리오: 2명의 플레이어

#### 1. 캐릭터 선택 완료

```
[Selection] Actor#1: 최종 선택 확정: [2, 4]
[Photon] 선택 결과를 Room Properties에 저장 (Key: CS1)

[Selection] Actor#2: 최종 선택 확정: [1, 3]
[Photon] 선택 결과를 Room Properties에 저장 (Key: CS2)
```

#### 2. 씬 전환

```
[MasterClient] 모든 플레이어 선택 완료. 맵 세팅 단계로 전환 RPC 전송
[RPC] StartMapSetupRPC 수신
[SceneTransition] 모든 플레이어 선택 완료, InGame 씬으로 전환 시작

========== 최종 캐릭터 선택 정보 ==========
총 플레이어 수: 2
Actor#1 (Player1): 선택 캐릭터 [2, 4]
Actor#2 (Player2): 선택 캐릭터 [1, 3]
==========================================

[MasterClient] InGame 씬 로드 명령 실행
```

#### 3. InGame 씬 로드

```
[InGame] InGame 씬 시작 (ActorNumber: 1)
[InGame] 방 이름: GameRoom, 플레이어 수: 2

[InGame] ========== 캐릭터 선택 정보 로드 시작 ==========
[InGame] Actor#1 (Player1): 캐릭터 [2, 4]
[InGame] Actor#2 (Player2): 캐릭터 [1, 3]
[InGame] ========================================
```

#### 4. 캐릭터 스폰

```
[InGame] 내 캐릭터 스폰 시작: [2, 4]
[InGame] 캐릭터 2 스폰 완료 (위치: (5.2, 0, 3.1))
[InGame] 캐릭터 4 스폰 완료 (위치: (5.2, 0, 5.4))
[InGame] 총 2개 캐릭터 스폰 완료
```

#### 5. 게임 시작

```
[InGame] 모든 플레이어의 스폰 완료 대기 중...
[MasterClient] 게임 시작 RPC 전송
[InGame] 게임 시작! (ActorNumber: 1)
```

---

## ⚠️ 주의사항

### 1. Resources 폴더 필수

캐릭터 프리팹은 **반드시 Resources 폴더에 있어야** `PhotonNetwork.Instantiate()`가 작동합니다.

```
Assets/
  └─ Resources/
      ├─ Character_1.prefab
      ├─ Character_2.prefab
      ├─ Character_3.prefab
      ├─ Character_4.prefab
      └─ Character_5.prefab
```

### 2. PhotonView 필수

모든 캐릭터 프리팹에 `PhotonView` 컴포넌트가 있어야 네트워크 동기화됩니다.

### 3. 씬 이름 일치

`PhotonNetwork.LoadLevel("InGame")`의 씬 이름이 Build Settings의 씬 이름과 **정확히 일치**해야 합니다.

### 4. Room Properties 지속성

씬이 전환되어도 `PhotonNetwork.CurrentRoom.CustomProperties`는 유지됩니다.
방을 나가기 전까지 데이터가 보존됩니다.

---

## 🔍 디버깅 팁

### 1. 선택 정보 확인

```csharp
// GameSceneManager에서 저장 시점 확인
Debug.Log($"저장된 선택: {string.Join(", ", selectedCharacters)}");

// InGameManager에서 로드 시점 확인
Debug.Log($"로드된 선택: {string.Join(", ", selection)}");
```

### 2. 씬 전환 확인

```csharp
// 씬 로드 전
Debug.Log($"현재 씬: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");

// InGame 씬 Start()에서
Debug.Log($"InGame 씬 진입 완료");
```

### 3. Room Properties 확인

```csharp
// 모든 Custom Properties 출력
foreach (var kvp in PhotonNetwork.CurrentRoom.CustomProperties)
{
    Debug.Log($"Key: {kvp.Key}, Value: {kvp.Value}");
}
```

---

## 🚀 다음 단계

InGameManager.cs의 `StartGameRPC()`에서 실제 게임 로직을 구현하세요:

```csharp
[PunRPC]
private void StartGameRPC()
{
    Debug.Log($"[InGame] 게임 시작!");
    isGameStarted = true;

    // TODO: 여기에 게임 시작 로직 추가
    // 1. 게임 타이머 시작
    // 2. 게임 UI 활성화 (체력바, 점수 등)
    // 3. 플레이어 입력 활성화
    // 4. 게임 목표/미션 표시
    // 5. 배경음악 재생
}
```

---

## 📚 참고 자료

- Photon Unity Networking 공식 문서: https://doc.photonengine.com/
- PhotonNetwork.LoadLevel(): 모든 클라이언트를 동기화하여 씬 전환
- Room Custom Properties: 방 단위로 데이터 공유
- PhotonNetwork.Instantiate(): 네트워크 오브젝트 생성

---

**작성일**: 2025-10-11  
**버전**: 1.0

