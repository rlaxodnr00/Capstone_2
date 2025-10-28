# AllTestScene 설정 가이드

## 개요

AllTestScene은 GameScene에서 캐릭터 선택 후 전환되는 테스트 씬입니다.  
네트워크 통신이 제대로 되었는지 확인하고, 턴제 게임 시작 시 선공을 결정합니다.

---

## 구현된 기능

### 1. 네트워크 통신 확인

- GameScene에서 선택한 캐릭터 정보를 Room Custom Properties에서 로드
- 양 측 플레이어의 선택 정보를 디버그로 출력
- 각 플레이어가 자신의 캐릭터를 가지고 있음을 확인

### 2. 턴제 게임 - 선공 결정

- 마스터 클라이언트가 랜덤으로 선공 플레이어 지정
- 선공 정보를 Room Custom Properties에 저장
- 디버그 로그로 선공 정보 표시

### 3. 게임 준비

- 양 플레이어가 캐릭터를 가지고 행동 가능한 상태로 설정
- TODO 주석으로 추가 구현 지점 표시

---

## Unity 설정 방법

### 1. AllTestScene 씬 열기

1. Unity Editor에서 `Assets/ksm_CF_Package/Scenes/AllTestScene.unity` 열기

### 2. 매니저 GameObject 생성 및 스크립트 연결

1. **Hierarchy 창에서 우클릭** → `Create Empty`
2. 이름을 `AllTestSceneManager`로 변경
3. **Inspector 창**에서 `Add Component` 버튼 클릭
4. `Photon View` 컴포넌트 추가
5. `AllTestScene Manager` 컴포넌트 추가

### 3. PhotonView 설정

1. **PhotonView** 컴포넌트에서:
   - `Ownership` → `Takeover` 또는 `Fixed`
   - `View ID` 자동 할당

### 4. 씬 저장 및 빌드 설정

1. **File → Save** (Ctrl+S)
2. **File → Build Settings**
3. AllTestScene이 목록에 있는지 확인
4. 없으면 **Add Open Scenes** 클릭

---

## 작동 방식

### 데이터 흐름

```
GameSceneManager (GameScene)
  ↓
선택 정보 저장: Room Custom Properties
  - Key: "CS1" (Actor#1의 선택)
  - Key: "CS2" (Actor#2의 선택)
  - Value: int[] (캐릭터 ID 배열)
  ↓
PhotonNetwork.LoadLevel("AllTestScene")
  ↓
AllTestSceneManager.Start()
  ↓
1. LoadAndDisplayPlayerSelections()
   - Room Properties에서 선택 정보 읽기
   - 디버그 출력
  ↓
2. DetermineFirstTurn()
   - 마스터가 랜덤으로 선공 결정
   - Room Properties에 저장
  ↓
3. StartGame()
   - 게임 시작
   - 양 플레이어가 캐릭터를 가지고 행동 가능
```

---

## 사용 예시

### 코드에서 사용하기

```csharp
// AllTestSceneManager 참조 가져오기
AllTestSceneManager manager = FindObjectOfType<AllTestSceneManager>();

// 내 캐릭터 가져오기
int[] myCharacters = manager.GetMyCharacters();
Debug.Log($"내 캐릭터: [{string.Join(", ", myCharacters)}]");

// 현재 내 턴인지 확인
bool isMyTurn = manager.IsMyTurn();

// 선공 플레이어 확인
int firstTurnPlayer = manager.GetFirstTurnPlayer();

// 모든 플레이어 선택 정보 가져오기
var allSelections = manager.GetAllPlayerSelections();
```

---

## 디버그 출력 예시

```
========== [AllTestScene] 캐릭터 선택 정보 로드 ==========
[AllTestScene] ✓ 내 캐릭터 (Actor#1): [2, 4]
[AllTestScene] - 상대 캐릭터 (Actor#2): [1, 3]
========== 총 2명의 플레이어 정보 로드 완료 ==========
[AllTestScene] ✓ 나는 2개의 캐릭터를 가지고 있습니다.

[MasterClient] ========== 선공 결정 ==========
[MasterClient] 랜덤 선택: Actor#1 선공!
[MasterClient] ===============================

========== [선공 정보] ==========
선공: 나 (Actor# 1)
✓ 내 턴
=============================

========== [게임 시작] ==========
현재 턴 플레이어: Actor#1
내 턴인가: True
내 캐릭터: [2, 4]
=============================
[AllTestScene] 게임 준비 완료. 양 플레이어가 캐릭터를 가지고 행동 가능합니다.
```

---

## 추가 구현 필요 사항

AllTestSceneManager.cs 파일 내 TODO 주석 부분:

```csharp
// TODO: 실제 게임 로직 시작
// - 캐릭터 스폰
// - UI 초기화
// - 턴 관리 시작
```

### 추천 구현 순서

1. **캐릭터 스폰**: myCharacters 배열을 기반으로 게임 오브젝트 생성
2. **UI 초기화**: 턴 표시, 캐릭터 정보 표시 등
3. **턴 관리**: 턴 전환 로직, 행동 가능 여부 관리
4. **행동 시스템**: 캐릭터 이동, 공격 등 실제 게임 로직

---

## 트러블슈팅

### 문제: 선택 정보가 로드되지 않음

**원인**: PhotonView가 제대로 설정되지 않았거나, 씬 전환이 제대로 되지 않음  
**해결**:

1. PhotonNetwork.AutomaticallySyncScene = true 확인
2. Console 로그에서 Room Properties 내용 확인

### 문제: 선공이 결정되지 않음

**원인**: 마스터 클라이언트가 바뀌었거나, Room Properties 저장 실패  
**해결**:

1. 마스터 클라이언트 권한 확인
2. OnRoomPropertiesUpdate 콜백이 호출되는지 확인

---

## 관련 파일

- `Assets/Script/AllTestSceneManager.cs` - AllTestScene 매니저
- `Assets/Script/GameSceneManager.cs` - 씬 전환 및 캐릭터 선택 관리
- `Assets/ksm_CF_Package/Scenes/AllTestScene.unity` - AllTestScene 씬

