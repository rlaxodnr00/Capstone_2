# 고정 스폰 지점 설정 가이드

## 개요

씬에 Transform만 있는 GameObject를 배치하여 고정 위치에 캐릭터를 스폰하는 방법입니다.

---

## 설정 방법

### 1. Scene에 스폰 지점 생성

**AllTestScene (또는 게임 씬) 열기**

```
1. Hierarchy 창에서 우클릭
2. Create Empty 선택
3. 이름: "SpawnPoint_Player1" (또는 원하는 이름)
4. Transform 설정:
   - Position: (-5, 0, 0) 또는 원하는 위치

5. 다시 Create Empty
6. 이름: "SpawnPoint_Player2"
7. Transform 설정:
   - Position: (5, 0, 0) 또는 원하는 위치
```

### 2. AllTestSceneManager에 연결

1. **AllTestSceneManager GameObject 선택**
2. **Inspector에서:**
   - `Spawn Points` 배열 크기: **2**
   - `Element 0`: SpawnPoint_Player1 드래그
   - `Element 1`: SpawnPoint_Player2 드래그

### 3. 여러 플레이어용 확장

최대 4명까지:

```
SpawnPoint_Player1
SpawnPoint_Player2
SpawnPoint_Player3
SpawnPoint_Player4
```

Inspector에서 배열 크기: **4**

---

## 코드 동작 방식

### 스폰 순서

```csharp
// ActorNumber 1인 플레이어 스폰
spawnPoints[0].position → (-5, 0, 0)

// ActorNumber 2인 플레이어 스폰
spawnPoints[1].position → (5, 0, 0)
```

### 백업 시스템

```csharp
if (spawnPoints[0] != null)
{
    // 고정 지점 사용
    position = spawnPoints[0].position;
}
else
{
    // 동적 계산 사용 (안전장치)
    position = CalculatePlayerSpawnPosition(1);
}
```

---

## 장점

### 1. 시각적 명확성

- Scene View에서 스폰 위치를 바로 확인 가능
- 위치 조정이 쉬움

### 2. 유연성

- 각 플레이어마다 다른 위치 설정 가능
- 지형에 맞춰 자유롭게 배치

### 3. 안정성

- 코드 변경 없이 위치만 수정 가능
- 실수 방지 (매직 넘버 제거)

### 4. 확장성

- 여러 스폰 지점 추가 용이
- 다양한 게임 모드 대응

---

## 예시 구조

### Scene Hierarchy

```
AllTestScene
├── AllTestSceneManager (GameObject)
│   └── AllTestSceneManager (Script)
│       ├── Spawn Points:
│       │   [0] SpawnPoint_Player1
│       │   [1] SpawnPoint_Player2
│       ├── Temporary Character Prefab
│       └── Player Camera
│
├── SpawnPoint_Player1 (Transform만)
│   └── Transform: (-5, 0, 0)
│
├── SpawnPoint_Player2 (Transform만)
│   └── Transform: (5, 0, 0)
│
└── Main Camera
```

---

## 디버그 확인

Console 출력:

```
[AllTestScene] Actor#1 캐릭터 스폰 시작
[AllTestScene] 고정 스폰 지점 사용: (-5, 0, 0)
[AllTestScene] ✓ 내 캐릭터 스폰 완료 (위치: (-5, 0, 0))
```

고정 지점 미설정시:

```
[AllTestScene] Actor#1 캐릭터 스폰 시작
[AllTestScene] 스폰 지점이 설정되지 않음. 동적 위치 사용: (-5, 0, 0)
```

---

## 추가 팁

### 복잡한 지형용

여러 층/폭발 위치:

```
SpawnPoint_LeftSide_Top
SpawnPoint_LeftSide_Bottom
SpawnPoint_RightSide_Top
SpawnPoint_RightSide_Bottom
```

### 팀 배치

좌우 분리:

```
LeftTeam
  ├── SpawnPoint_1
  ├── SpawnPoint_2
RightTeam
  ├── SpawnPoint_1
  ├── SpawnPoint_2
```

---

## 트러블슈팅

### 문제: 캐릭터가 서로 겹쳐서 스폰됨

**원인:** 동일 위치에 스폰 지점

**해결:** 각 스폰 지점을 최소 3유닛 이상 떨어뜨리기

### 문제: 스폰이 안 됨

**확인:**

1. SpawnPoints 배열이 할당되었는지
2. GameObject가 활성화되어 있는지
3. Transform 위치가 유효한지

### 문제: 잘못된 위치에 스폰

**확인:**

1. 배열 인덱스: `spawnPoints[ActorNumber - 1]`
2. ActorNumber 1 → spawnPoints[0]
3. ActorNumber 2 → spawnPoints[1]

---

이 방식으로 안정적이고 유연한 스폰 시스템을 구축할 수 있습니다!

