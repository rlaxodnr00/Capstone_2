# 멀티플레이 캐릭터 구조 가이드

## 개요

이 문서는 멀티플레이 환경에서 캐릭터를 선택, 할당, 스폰하는 전체 구조를 설명합니다.

---

## 전체 흐름

```
1. GameScene (캐릭터 선택)
   ↓
2. Room Custom Properties에 선택 정보 저장
   - Key: "CS1" → Value: [2, 4] (Actor#1의 선택)
   - Key: "CS2" → Value: [1, 3] (Actor#2의 선택)
   ↓
3. AllTestScene으로 전환
   ↓
4. AllTestSceneManager
   - 선택 정보 로드
   - Inspector에 할당된 프리팹 배열 참조
   - 캐릭터 ID → 프리팹 인덱스 매핑
   ↓
5. PhotonNetwork.Instantiate()로 네트워크 스폰
   - 각 플레이어가 자신의 캐릭터만 제어
```

---

## 1. 캐릭터 프리팹 구조

### Inspector에서 할당

```csharp
[Header("캐릭터 프리팹 (캐릭터 ID와 매칭: Index 0 = Character ID 1)")]
public GameObject[] characterPrefabs; // 인스펙터에서 할당
```

**매핑 규칙:**

- `characterPrefabs[0]` → 캐릭터 ID 1
- `characterPrefabs[1]` → 캐릭터 ID 2
- `characterPrefabs[2]` → 캐릭터 ID 3
- `characterPrefabs[3]` → 캐릭터 ID 4
- `characterPrefabs[4]` → 캐릭터 ID 5

### Unity Inspector 설정

1. **AllTestScene 열기**
2. **AllTestSceneManager GameObject 선택**
3. **Inspector에서:**
   - `Character Prefabs` 배열 크기: 5
   - 각 슬롯에 캐릭터 프리팹 할당
     ```
     Element 0: CharacterID_1_Prefab
     Element 1: CharacterID_2_Prefab
     Element 2: CharacterID_3_Prefab
     Element 3: CharacterID_4_Prefab
     Element 4: CharacterID_5_Prefab
     ```

---

## 2. 선택 정보 전달 방식

### GameScene에서 선택

```csharp
// GameSceneManager.cs
public void CompleteCharacterSelection(bool isTimeout)
{
    // 선택한 캐릭터 ID 배열 (예: [2, 4])
    int[] selectedCharacters = new List<int> { 2, 4 };

    // Room Custom Properties에 저장
    Hashtable props = new Hashtable
    {
        { "CS1", selectedCharacters.ToArray() } // Actor#1의 선택
    };
    PhotonNetwork.CurrentRoom.SetCustomProperties(props);
}
```

### AllTestScene에서 로드

```csharp
// AllTestSceneManager.cs
private void LoadAndDisplayPlayerSelections()
{
    foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
    {
        string key = "CS" + player.ActorNumber;
        int[] selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];

        // myCharacters = [2, 4]
    }
}
```

---

## 3. 캐릭터 스폰 과정

### 스폰 로직

```csharp
private void SpawnMyCharacters()
{
    foreach (int characterId in myCharacters) // [2, 4]
    {
        // ID를 인덱스로 변환
        int prefabIndex = characterId - 1; // 2 → 1, 4 → 3

        // 프리팹 가져오기
        GameObject prefab = characterPrefabs[prefabIndex];

        // 위치 계산
        Vector3 spawnPos = CalculateSpawnPosition(spawnedCharacters.Count);

        // 네트워크 스폰
        GameObject spawned = PhotonNetwork.Instantiate(
            prefab.name,  // 프리팹 이름
            spawnPos,     // 위치
            Quaternion.identity
        );

        spawnedCharacters[characterId] = spawned;
    }
}
```

### PhotonNetwork.Instantiate의 역할

1. **마스터 클라이언트에서 스폰**

   - 마스터가 PhotonNetwork.Instantiate 호출
   - Photon 서버가 모든 클라이언트에 스폰 명령 전달

2. **모든 클라이언트에 동기화**

   - 모든 클라이언트가 동일한 캐릭터 생성
   - 위치, 회전, 상태가 네트워크로 동기화됨

3. **소유권 관리**
   - PhotonView로 캐릭터 소유권 확인
   - 각 플레이어는 자신의 캐릭터만 제어 가능

---

## 4. 멀티플레이 캐릭터 식별

### 캐릭터 식별 방법

```csharp
// 1. ActorNumber로 플레이어 구분
int myActorNumber = PhotonNetwork.LocalPlayer.ActorNumber;

// 2. 선택한 캐릭터 ID로 식별
foreach (int characterId in myCharacters)
{
    GameObject myChar = spawnedCharacters[characterId];
    // myChar는 내가 제어하는 캐릭터
}

// 3. PhotonView로 소유권 확인
PhotonView pv = myCharacter.GetComponent<PhotonView>();
if (pv.IsMine) // 내가 제어하는 캐릭터
{
    // 이동, 공격 등 입력 처리
}
```

### 제어 가능 여부 확인

```csharp
// PhotonView.IsMine으로 현재 플레이어가 소유자인지 확인
bool canControl = character.GetComponent<PhotonView>().IsMine;

if (canControl)
{
    // 입력 처리
    HandleMovement();
    HandleAttack();
}
```

---

## 5. 전체 예시 코드

### Inspector 설정

```csharp
public class AllTestSceneManager : MonoBehaviourPunCallbacks
{
    [Header("캐릭터 프리팹")]
    public GameObject[] characterPrefabs; // Inspector에서 할당

    private int[] myCharacters; // [2, 4]
    private Dictionary<int, GameObject> spawnedCharacters;

    void Start()
    {
        // 1. 선택 정보 로드
        myCharacters = LoadMyCharacterSelection(); // [2, 4]

        // 2. 캐릭터 스폰
        SpawnMyCharacters();
    }

    void SpawnMyCharacters()
    {
        foreach (int characterId in myCharacters) // 2, 4
        {
            int prefabIndex = characterId - 1; // 1, 3
            GameObject prefab = characterPrefabs[prefabIndex];

            Vector3 pos = CalculatePosition(spawnedCharacters.Count);
            GameObject spawned = PhotonNetwork.Instantiate(prefab.name, pos, Quaternion.identity);

            spawnedCharacters[characterId] = spawned;
        }
    }
}
```

### Unity 에디터 설정

1. **Resources 폴더 생성**

   ```
   Assets/Resources/
   ```

2. **캐릭터 프리팹을 Resources에 배치**

   ```
   Assets/Resources/CharacterID_1_Prefab.prefab
   Assets/Resources/CharacterID_2_Prefab.prefab
   Assets/Resources/CharacterID_3_Prefab.prefab
   Assets/Resources/CharacterID_4_Prefab.prefab
   Assets/Resources/CharacterID_5_Prefab.prefab
   ```

3. **Inspector에서 연결**
   - AllTestSceneManager 선택
   - Character Prefabs 배열에 프리팹 할당

---

## 6. 주의사항

### Resources 폴더 필요

`PhotonNetwork.Instantiate()`는 **Resources 폴더**에 있는 프리팹만 로드할 수 있습니다.

```
Assets/Resources/
  └── CharacterID_1_Prefab.prefab
  └── CharacterID_2_Prefab.prefab
  ...
```

### PhotonView 필수

스폰되는 캐릭터 프리팹에 **PhotonView** 컴포넌트가 있어야 합니다.

- 동기화할 스크립트는 PhotonView에 등록
- `Observable Components`에 Transform 등 추가

### 네트워크 스폰 권한

**마스터 클라이언트만** 스폰할 수 있도록 제한하는 것을 권장합니다.

```csharp
private void SpawnMyCharacters()
{
    if (!PhotonNetwork.IsMasterClient)
    {
        // 클라이언트는 스폰하지 않고, 마스터의 스폰을 받음
        return;
    }

    // 마스터만 스폰
    // ...
}
```

---

## 7. 디버그 예시

```
========== [캐릭터 스폰 시작] ==========
[AllTestScene] ✓ 캐릭터 ID 2 스폰 완료 (위치: (0, 0, 3))
[AllTestScene] ✓ 캐릭터 ID 4 스폰 완료 (위치: (0, 0, -3))
========== 총 2개의 캐릭터 스폰 완료 ==========
```

---

## 8. 관련 파일

- `Assets/Script/AllTestSceneManager.cs` - 캐릭터 스폰 로직
- `Assets/Script/GameSceneManager.cs` - 캐릭터 선택 및 저장
- `Assets/A_CharacterScript/PlayerScript/` - 캐릭터 스크립트들

---

## 요약

1. **Inspector에 프리팹 배열 할당**
2. **캐릭터 ID → 프리팹 인덱스 매핑**
3. **Room Properties에서 선택 정보 로드**
4. **PhotonNetwork.Instantiate로 네트워크 스폰**
5. **각 플레이어가 자신의 캐릭터만 제어**

이 구조로 멀티플레이 환경에서 각 플레이어가 다른 캐릭터를 가지고 플레이할 수 있습니다!

