# 네트워크 디버깅 가이드

## 문제 진단 및 해결 방법

### 1. 프리팹이 Resources 폴더에 없음

**에러:**

```
프리팹 '{prefabName}'을 Resources 폴더에서 찾을 수 없습니다!
```

**해결:**

1. Hierarchy에서 캐릭터 선택
2. Project 창에서 Prefabs 폴더 확인
3. 프리팹을 `Assets/Resources` 폴더로 이동
4. 프리팹 이름 확인 (확장자 `.prefab` 포함 안 함)

```
올바른 경로:
Assets/Resources/TemporaryCharacter.prefab

잘못된 경로:
Assets/Prefabs/TemporaryCharacter.prefab (오류!)
```

### 2. PhotonView가 없음

**에러:**

```
PhotonView가 없습니다!
```

**해결:**

1. 프리팹 선택
2. Inspector → `Add Component` → `Photon View` 추가
3. PhotonView 설정:
   - Ownership: `Takeover` 또는 `Fixed`
   - View ID: 자동 할당됨
4. 프리팹 저장

### 3. 캐릭터 스폰이 안 됨

**에러:**

```
캐릭터 스폰 실패! (null 반환)
```

**확인사항:**

1. 마스터 클라이언트만 스폰함 (현재 구현)
2. Console에서 상세 로그 확인
3. 프리팹 이름이 정확한지 확인
4. Resources 폴더 경로 확인

### 4. Unity 에러

**에러:**

```
Assertion failed on expression: '!(o->TestHideFlag...'
```

**원인:**

- PhotonView 설정 문제
- 프리팹 저장 문제
- GameObject가 제대로 프리팹화되지 않음

**해결:**

1. 프리팹 다시 만들기:
   - Hierarchy에서 캐릭터 선택
   - Project에서 Prefabs 폴더 선택
   - 드래그앤드롭으로 새 프리팹 생성
2. PhotonView 다시 추가
3. Resources 폴더로 이동
4. Inspector에서 이름 확인

### 5. 캐릭터가 보이지 않음 (체력바만 보임)

**원인:**

- 스폰은 되었지만 메시/렌더러가 없음
- 카메라 위치 문제
- 스폰 위치가 잘못됨

**해결:**

1. Console에서 스폰 위치 확인:
   ```
   [AllTestScene] ✓ 내 캐릭터 스폰 완료 (위치: (-5, 0, 0))
   ```
2. Scene View에서 해당 위치 확인
3. 카메라가 스폰 위치를 보고 있는지 확인

### 6. 이동이 안 됨

**원인:**

- PhotonView.IsMine 체크 실패
- 이동 스크립트가 없음
- 입력 처리 스크립트가 없음

**해결:**

1. 캐릭터에 이동 스크립트 추가 (예: Rigidbody2D + 이동 스크립트)
2. PhotonView.IsMine 체크:
   ```csharp
   PhotonView pv = GetComponent<PhotonView>();
   if (pv.IsMine) {
       // 이동 처리
   }
   ```
3. Update()에서 입력 처리

### 7. 카메라가 따라가지 않음

**원인:**

- mySpawnedCharacter가 null
- playerCamera가 null

**해결:**

1. Console에서 확인:
   ```
   [AllTestScene] 내 캐릭터를 찾았습니다!
   ```
2. 카메라 자동 할당 확인 (SetupCamera 메서드)
3. cameraOffset 값 조정

---

## 디버그 로그 확인법

Unity Console에서 다음 로그를 확인하세요:

### 정상 작동시:

```
========== [AllTestScene] 캐릭터 선택 정보 로드 ==========
[AllTestScene] ✓ 내 캐릭터 (Actor#1): [2, 4]
========== [임시 캐릭터 스폰] ==========
[AllTestScene] 스폰할 프리팹 이름: TemporaryCharacter
[AllTestScene] Actor#1 캐릭터 스폰 시작
[AllTestScene] PhotonNetwork.Instantiate 호출: TemporaryCharacter, 위치: (-5, 0, 0)
[AllTestScene] PhotonView 발견 - IsMine: True, OwnerActorNr: 1
[AllTestScene] ✓ 내 캐릭터 스폰 완료 (Actor#1, 위치: (-5, 0, 0))
========== 총 1개의 캐릭터 스폰 완료 ==========
```

### 문제 발생시:

```
[AllTestScene] 스폰할 프리팹 이름: TemporaryCharacter
[AllTestScene] 프리팹 'TemporaryCharacter'을 Resources 폴더에서 찾을 수 없습니다! (프리팹 이름 오류)
또는
[AllTestScene] PhotonView가 없습니다! (Actor#1) (PhotonView 미설정)
또는
[AllTestScene] ✗ Actor#1 캐릭터 스폰 실패! (null 반환) (스폰 실패)
```

---

## 문제 해결 체크리스트

- [ ] 프리팹이 `Assets/Resources/` 폴더에 있음
- [ ] 프리팹 이름이 정확함 (예: `TemporaryCharacter`)
- [ ] 프리팹에 PhotonView 컴포넌트가 있음
- [ ] 프리팹에 메시/렌더러가 있어 보임
- [ ] Unity Inspector에서 AllTestSceneManager 설정:
  - [ ] Temporary Character Prefab 할당
  - [ ] Use Temporary Character 체크
- [ ] Console에서 디버그 로그 확인
- [ ] 다른 플레이어도 연결되어 있음

---

## 추가 도움말

프리팹 준비 방법:

1. GameObject 생성
2. Transform, MeshRenderer, MeshFilter 추가
3. PhotonView 추가
4. Prefab으로 저장
5. Resources 폴더로 이동
6. 이름 설정 (예: "TemporaryCharacter")

이동 스크립트 예시:

```csharp
public class SimpleMove : MonoBehaviour
{
    public float speed = 5f;
    private PhotonView pv;
    private Rigidbody2D rb;

    void Start()
    {
        pv = GetComponent<PhotonView>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (!pv.IsMine) return; // 나의 캐릭터만 제어

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        Vector2 move = new Vector2(h, v).normalized * speed;
        rb.velocity = move;
    }
}
```

