using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using System.Linq;
using System;

// AllTestScene에서 네트워크 통신 및 게임 시작을 관리합니다.
[RequireComponent(typeof(PhotonView))]
public class AllTestSceneManager : MonoBehaviourPunCallbacks
{
    // === 상수 키 정의 ===
    private const string PROP_CHAR_SELECTION = "CS";      // 캐릭터 선택 결과
    private const string PROP_FIRST_TURN = "FirstTurn";    // 선공 플레이어

    // === 플레이어 정보 ===
    private Dictionary<int, int[]> playerSelections = new Dictionary<int, int[]>();
    private int[] myCharacters; // 내가 선택한 캐릭터 ID 배열
    private int firstTurnPlayerActorNumber = -1; // 선공 플레이어 ActorNumber

    // === 게임 상태 ===
    private bool isGameStarted = false;
    private int currentTurnPlayer = -1; // 현재 턴 플레이어

    // === 캐릭터 프리팹 ===
    [Header("임시 테스트용 캐릭터 프리팹")]
    public GameObject temporaryCharacterPrefab; // 임시 캐릭터 (각 플레이어마다 1개씩 스폰)

    [Header("나중에 사용할 캐릭터 프리팹 배열 (캐릭터 ID와 매칭: Index 0 = Character ID 1)")]
    public GameObject[] characterPrefabs; // 인스펙터에서 할당

    [Header("테스트 모드 설정")]
    public bool useTemporaryCharacter = true; // true: 임시 캐릭터 사용, false: 선택한 캐릭터 사용

    // === 스폰된 캐릭터 ===
    private GameObject mySpawnedCharacter; // 내가 조종하는 캐릭터
    private Dictionary<int, GameObject> spawnedCharacters = new Dictionary<int, GameObject>(); // <ActorNumber, GameObject> (모든 플레이어의 캐릭터)

    [Header("스폰 위치 설정")]
    public Transform[] spawnPoints; // Scene에 배치한 고정 스폰 위치 (인덱스 = ActorNumber - 1)
    // 예: spawnPoints[0] = Actor#1 위치, spawnPoints[1] = Actor#2 위치

    [Header("카메라 설정")]
    public Camera playerCamera; // 플레이어 카메라 (자동 할당 또는 Inspector에서 할당)
    public Vector3 cameraOffset = new Vector3(0, 10, -10); // 캐릭터에서 카메라까지의 오프셋
    public bool useTurnBasedCamera = false; // true면 TurnManager가 카메라 제어

    // PhotonView 참조
    private PhotonView photonView;

    void Awake()
    {
        photonView = GetComponent<PhotonView>();
    }

    void Start()
    {
        Debug.Log($"[AllTestScene] 씬 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        Debug.Log($"[AllTestScene] 방 이름: {PhotonNetwork.CurrentRoom.Name}, 플레이어 수: {PhotonNetwork.CurrentRoom.PlayerCount}");

        // 1. 선택 정보 로드 및 확인
        LoadAndDisplayPlayerSelections();

        // 2. 선공 결정
        DetermineFirstTurn();

        // 3. 배치 페이즈 (임시로 자동 배치)
        if (useTemporaryCharacter)
        {
            // 임시 캐릭터로 테스트: 바로 스폰
            SpawnTemporaryCharacters();
        }
        else
        {
            // 나중에 사용: 배치 페이즈 후 스폰
            // TODO: StartPlacementPhase();
            SpawnSelectedCharacters();
        }

        // 4. 카메라 설정
        SetupCamera();

        // 5. 게임 준비 완료
        OnGameReady();
    }

    // ===================================
    // 1) 선택 정보 로드 및 확인
    // ===================================
    private void LoadAndDisplayPlayerSelections()
    {
        Debug.Log("========== [AllTestScene] 캐릭터 선택 정보 로드 ==========");

        foreach (var player in PhotonNetwork.CurrentRoom.Players.Values)
        {
            string key = PROP_CHAR_SELECTION + player.ActorNumber;

            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(key))
            {
                int[] selection = PhotonNetwork.CurrentRoom.CustomProperties[key] as int[];
                playerSelections[player.ActorNumber] = selection;

                if (player.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
                {
                    myCharacters = selection;
                    Debug.Log($"[AllTestScene]  내 캐릭터 (Actor#{player.ActorNumber}): [{string.Join(", ", myCharacters)}]");
                }
                else
                {
                    Debug.Log($"[AllTestScene]  상대 캐릭터 (Actor#{player.ActorNumber}): [{string.Join(", ", selection)}]");
                }
            }
            else
            {
                Debug.LogError($"[AllTestScene]  Actor#{player.ActorNumber} 선택 정보 없음");
            }
        }

        Debug.Log($"========== 총 {playerSelections.Count}명의 플레이어 정보 로드 완료 ==========");

        // 각 플레이어의 캐릭터를 가지고 있는지 확인
        if (myCharacters != null && myCharacters.Length > 0)
        {
            Debug.Log($"[AllTestScene]  나는 {myCharacters.Length}개의 캐릭터를 가지고 있습니다.");
        }
        else
        {
            Debug.LogWarning("[AllTestScene]  내 캐릭터 정보가 없습니다.");
        }
    }

    // ===================================
    // 2) 선공 결정 (턴제 게임)
    // ===================================
    private void DetermineFirstTurn()
    {
        // 마스터 클라이언트가 선공 결정
        if (PhotonNetwork.IsMasterClient)
        {
            // 이미 결정되었는지 확인
            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PROP_FIRST_TURN))
            {
                firstTurnPlayerActorNumber = (int)PhotonNetwork.CurrentRoom.CustomProperties[PROP_FIRST_TURN];
                Debug.Log($"[MasterClient] 이미 결정된 선공: Actor#{firstTurnPlayerActorNumber}");
            }
            else
            {
                // 새로 결정
                SelectFirstTurn();
            }
        }
        else
        {
            // 클라이언트는 Room Properties에서 읽기
            if (PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(PROP_FIRST_TURN))
            {
                firstTurnPlayerActorNumber = (int)PhotonNetwork.CurrentRoom.CustomProperties[PROP_FIRST_TURN];
                Debug.Log($"[Client] 선공 플레이어: Actor#{firstTurnPlayerActorNumber}");
            }
        }
    }

    private void SelectFirstTurn()
    {
        var players = PhotonNetwork.CurrentRoom.Players.Values.ToList();
        if (players.Count < 2)
        {
            Debug.LogError("[MasterClient] 플레이어가 2명 미만입니다!");
            return;
        }

        // 랜덤으로 선공 선택
        int randomIndex = UnityEngine.Random.Range(0, players.Count);
        firstTurnPlayerActorNumber = players[randomIndex].ActorNumber;

        // Room Custom Properties에 저장
        Hashtable props = new Hashtable
        {
            { PROP_FIRST_TURN, firstTurnPlayerActorNumber }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        // 디버그 출력
        Debug.Log($"[MasterClient] ========== 선공 결정 ==========");
        Debug.Log($"[MasterClient] 랜덤 선택: Actor#{firstTurnPlayerActorNumber} 선공!");
        Debug.Log($"[MasterClient] ===============================");
    }

    // Room Properties 변경 감지
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        if (propertiesThatChanged.ContainsKey(PROP_FIRST_TURN))
        {
            firstTurnPlayerActorNumber = (int)propertiesThatChanged[PROP_FIRST_TURN];
            Debug.Log($"[Client] 선공 플레이어 업데이트: Actor#{firstTurnPlayerActorNumber}");

            // 선공 정보 표시
            DisplayFirstTurnInfo();
        }
    }

    private void DisplayFirstTurnInfo()
    {
        string firstTurnName = firstTurnPlayerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber
            ? "나 (Actor# " + firstTurnPlayerActorNumber + ")"
            : "상대방 (Actor# " + firstTurnPlayerActorNumber + ")";

        Debug.Log("========== [선공 정보] ==========");
        Debug.Log($"선공: {firstTurnName}");
        Debug.Log($"{firstTurnPlayerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber}내 턴");
        Debug.Log("=============================");
    }

    // ===================================
    // 3) 게임 시작
    // ===================================
    private void StartGame()
    {
        if (isGameStarted)
        {
            Debug.Log("[AllTestScene] 이미 게임이 시작되었습니다.");
            return;
        }

        isGameStarted = true;
        currentTurnPlayer = firstTurnPlayerActorNumber;

        Debug.Log("========== [게임 시작] ==========");
        Debug.Log($"현재 턴 플레이어: Actor#{currentTurnPlayer}");
        Debug.Log($"내 턴인가: {currentTurnPlayer == PhotonNetwork.LocalPlayer.ActorNumber}");
        Debug.Log($"내 캐릭터: [{string.Join(", ", myCharacters)}]");
        Debug.Log("=============================");

        // 선공 정보 표시
        DisplayFirstTurnInfo();

        // 실제 게임 로직 시작은 Start()에서 처리됨
    }

    // ===================================
    // 유틸리티
    // ===================================

    public int[] GetMyCharacters()
    {
        return myCharacters;
    }

    public bool IsMyTurn()
    {
        return currentTurnPlayer == PhotonNetwork.LocalPlayer.ActorNumber;
    }

    public int GetFirstTurnPlayer()
    {
        return firstTurnPlayerActorNumber;
    }

    public Dictionary<int, int[]> GetAllPlayerSelections()
    {
        return playerSelections;
    }

    // ===================================
    // 4) 임시 캐릭터 스폰 (테스트용)
    // ===================================

    private void SpawnTemporaryCharacters()
    {
        Debug.Log("========== [임시 캐릭터 스폰] ==========");

        if (temporaryCharacterPrefab == null)
        {
            Debug.LogError("[AllTestScene] 임시 캐릭터 프리팹이 설정되지 않았습니다! Inspector에서 할당해주세요.");
            return;
        }

        // 프리팹 이름 확인
        string prefabName = temporaryCharacterPrefab.name;
        Debug.Log($"[AllTestScene] 스폰할 프리팹 이름: {prefabName}");

        // Resources 폴더에 있는지 확인
        GameObject testPrefab = Resources.Load<GameObject>(prefabName);
        if (testPrefab == null)
        {
            Debug.LogError($"[AllTestScene] 프리팹 '{prefabName}'을 Resources 폴더에서 찾을 수 없습니다! Assets/Resources/{prefabName}.prefab 경로를 확인하세요.");
            return;
        }

        // 지면(Ground) 확인 및 생성 (마스터만)
        if (PhotonNetwork.IsMasterClient)
        {
            CheckAndCreateGround();
        }

        // ⭐ 중요: 각 플레이어가 자신의 캐릭터를 직접 스폰합니다
        Debug.Log($"[AllTestScene] Actor#{PhotonNetwork.LocalPlayer.ActorNumber} 자신의 캐릭터 스폰 시작");

        // 스폰 위치 가져오기 (내 ActorNumber에 맞는 위치)
        Vector3 spawnPosition;
        int myActorNumber = PhotonNetwork.LocalPlayer.ActorNumber;
        
        if (spawnPoints != null && myActorNumber - 1 < spawnPoints.Length && spawnPoints[myActorNumber - 1] != null)
        {
            // 고정 스폰 지점 사용
            spawnPosition = spawnPoints[myActorNumber - 1].position;
            Debug.Log($"[AllTestScene] 고정 스폰 지점 사용: {spawnPosition}");
        }
        else
        {
            // 동적 계산 사용 (백업)
            spawnPosition = CalculatePlayerSpawnPosition(myActorNumber);
            Debug.LogWarning($"[AllTestScene] 스폰 지점이 설정되지 않음. 동적 위치 사용: {spawnPosition}");
        }

        // 네트워크 스폰
        Debug.Log($"[AllTestScene] PhotonNetwork.Instantiate 호출: {prefabName}, 위치: {spawnPosition}");
        
        try
        {
            GameObject spawnedCharacter = PhotonNetwork.Instantiate(
                prefabName,
                spawnPosition,
                Quaternion.identity
            );

            if (spawnedCharacter != null)
            {
                spawnedCharacters[myActorNumber] = spawnedCharacter;

                // 컴포넌트 확인
                Rigidbody rb3D = spawnedCharacter.GetComponent<Rigidbody>();
                Rigidbody2D rb2D = spawnedCharacter.GetComponent<Rigidbody2D>();
                Collider col3D = spawnedCharacter.GetComponent<Collider>();
                Collider2D col2D = spawnedCharacter.GetComponent<Collider2D>();
                
                Debug.Log($"[AllTestScene] 컴포넌트 확인:");
                Debug.Log($"  - Rigidbody (3D): {(rb3D != null ? "있음" : "없음")}");
                Debug.Log($"  - Rigidbody2D: {(rb2D != null ? "있음" : "없음")}");
                Debug.Log($"  - Collider (3D): {(col3D != null ? "있음" : "없음")}");
                Debug.Log($"  - Collider2D: {(col2D != null ? "있음" : "없음")}");

                // 내가 조종하는 캐릭터인지 확인
                PhotonView pv = spawnedCharacter.GetComponent<PhotonView>();
                if (pv != null)
                {
                    Debug.Log($"[AllTestScene] PhotonView 발견 - IsMine: {pv.IsMine}, OwnerActorNr: {pv.OwnerActorNr}");
                    
                    if (pv.IsMine)
                    {
                        mySpawnedCharacter = spawnedCharacter;
                        Debug.Log($"[AllTestScene] ✓ 내 캐릭터 스폰 완료 (Actor#{myActorNumber}, 위치: {spawnPosition})");
                    }
                    else
                    {
                        Debug.LogWarning($"[AllTestScene] ⚠️ 스폰했는데 IsMine이 false입니다! 소유권 문제 발생");
                    }
                }
                else
                {
                    Debug.LogWarning($"[AllTestScene] PhotonView가 없습니다!");
                }
            }
            else
            {
                Debug.LogError($"[AllTestScene] ✗ 캐릭터 스폰 실패! (null 반환)");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[AllTestScene] 스폰 중 예외 발생: {e.Message}");
        }

        Debug.Log($"========== 내 캐릭터 스폰 완료 ==========");
    }

    // 지면(Ground) 확인 및 생성
    private void CheckAndCreateGround()
    {
        // 기존 지면이 있는지 확인
        GameObject existingGround = GameObject.Find("Ground");
        
        if (existingGround == null)
        {
            Debug.Log("[AllTestScene] 지면(Ground)이 없습니다. 동적으로 생성합니다.");
            
            // 지면 GameObject 생성
            existingGround = new GameObject("Ground");
            existingGround.transform.position = new Vector3(0, -5, 0); // Y=-5 위치에 배치
            
            // SpriteRenderer 추가 (2D 플랫폼 게임)
            SpriteRenderer sr = existingGround.AddComponent<SpriteRenderer>();
            sr.color = Color.gray;
            
            // BoxCollider2D 추가 (물리 충돌)
            BoxCollider2D collider = existingGround.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(50, 1); // 넓이 50, 높이 1
            
            Debug.Log("[AllTestScene] ✓ 지면 생성 완료 (크기: 50x1, 위치: Y=-5)");
        }
        else
        {
            Debug.Log("[AllTestScene] 지면이 이미 존재합니다.");
        }
    }

    // ===================================
    // 5) 선택한 캐릭터 스폰 (나중에 사용)
    // ===================================

    private void SpawnSelectedCharacters()
    {
        if (myCharacters == null || myCharacters.Length == 0)
        {
            Debug.LogWarning("[AllTestScene] 스폰할 캐릭터가 없습니다!");
            return;
        }

        if (characterPrefabs == null || characterPrefabs.Length == 0)
        {
            Debug.LogError("[AllTestScene] 캐릭터 프리팹 배열이 설정되지 않았습니다! Inspector에서 할당해주세요.");
            return;
        }

        Debug.Log("========== [선택한 캐릭터 스폰 시작] ==========");

        foreach (int characterId in myCharacters)
        {
            // 캐릭터 ID (1~5)를 배열 인덱스 (0~4)로 변환
            int prefabIndex = characterId - 1;

            if (prefabIndex < 0 || prefabIndex >= characterPrefabs.Length)
            {
                Debug.LogError($"[AllTestScene] 캐릭터 ID {characterId}에 해당하는 프리팹 인덱스가 범위를 벗어남!");
                continue;
            }

            if (characterPrefabs[prefabIndex] == null)
            {
                Debug.LogError($"[AllTestScene] 캐릭터 ID {characterId} (인덱스 {prefabIndex}) 프리팹이 null입니다!");
                continue;
            }

            // 스폰 위치 계산
            Vector3 spawnPosition = CalculateSpawnPosition(spawnedCharacters.Count);

            // 네트워크 스폰
            GameObject spawnedCharacter = PhotonNetwork.Instantiate(
                characterPrefabs[prefabIndex].name,
                spawnPosition,
                Quaternion.identity
            );

            if (spawnedCharacter != null)
            {
                spawnedCharacters[characterId] = spawnedCharacter;
                Debug.Log($"[AllTestScene] ✓ 캐릭터 ID {characterId} 스폰 완료 (위치: {spawnPosition})");
            }
            else
            {
                Debug.LogError($"[AllTestScene] ✗ 캐릭터 ID {characterId} 스폰 실패!");
            }
        }

        Debug.Log($"========== 총 {spawnedCharacters.Count}개의 캐릭터 스폰 완료 ==========");
    }

    // ===================================
    // 6) 캐릭터 스폰 (기존 메서드, 유지)
    // ===================================

    private void SpawnMyCharacters()
    {
        if (myCharacters == null || myCharacters.Length == 0)
        {
            Debug.LogWarning("[AllTestScene] 스폰할 캐릭터가 없습니다!");
            return;
        }

        if (characterPrefabs == null || characterPrefabs.Length == 0)
        {
            Debug.LogError("[AllTestScene] 캐릭터 프리팹 배열이 설정되지 않았습니다! Inspector에서 할당해주세요.");
            return;
        }

        Debug.Log("========== [캐릭터 스폰 시작] ==========");

        foreach (int characterId in myCharacters)
        {
            // 캐릭터 ID (1~5)를 배열 인덱스 (0~4)로 변환
            int prefabIndex = characterId - 1;

            if (prefabIndex < 0 || prefabIndex >= characterPrefabs.Length)
            {
                Debug.LogError($"[AllTestScene] 캐릭터 ID {characterId}에 해당하는 프리팹 인덱스가 범위를 벗어남!");
                continue;
            }

            if (characterPrefabs[prefabIndex] == null)
            {
                Debug.LogError($"[AllTestScene] 캐릭터 ID {characterId} (인덱스 {prefabIndex}) 프리팹이 null입니다!");
                continue;
            }

            // 스폰 위치 계산
            Vector3 spawnPosition = CalculateSpawnPosition(spawnedCharacters.Count);

            // 네트워크 스폰
            GameObject spawnedCharacter = PhotonNetwork.Instantiate(
                characterPrefabs[prefabIndex].name,
                spawnPosition,
                Quaternion.identity
            );

            if (spawnedCharacter != null)
            {
                spawnedCharacters[characterId] = spawnedCharacter;
                Debug.Log($"[AllTestScene] ✓ 캐릭터 ID {characterId} 스폰 완료 (위치: {spawnPosition})");
            }
            else
            {
                Debug.LogError($"[AllTestScene] ✗ 캐릭터 ID {characterId} 스폰 실패!");
            }
        }

        Debug.Log($"========== 총 {spawnedCharacters.Count}개의 캐릭터 스폰 완료 ==========");
    }

    // 스폰 위치 계산 (테스트용 간단한 배치)
    private Vector3 CalculateSpawnPosition(int index)
    {
        // 간단한 원형 배치
        float radius = 3f;
        float angle = (360f / Mathf.Max(1, myCharacters.Length)) * index;
        
        float x = Mathf.Sin(angle * Mathf.Deg2Rad) * radius;
        float z = Mathf.Cos(angle * Mathf.Deg2Rad) * radius;
        
        return new Vector3(x, 0, z);
    }

    // 플레이어별 스폰 위치 계산 (백업 - spawnPoints가 없을 때 사용)
    private Vector3 CalculatePlayerSpawnPosition(int actorNumber)
    {
        // ActorNumber가 1이면 왼쪽, 2이면 오른쪽
        float x = (actorNumber == 1) ? -5f : 5f;
        return new Vector3(x, 0, 0);
    }

    // ===================================
    // 7) 카메라 설정
    // ===================================

    private void SetupCamera()
    {
        // 카메라 찾기
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
            
            if (playerCamera == null)
            {
                Debug.LogWarning("[AllTestScene] 메인 카메라가 없어 새로 생성합니다.");
                GameObject cameraObj = new GameObject("PlayerCamera");
                playerCamera = cameraObj.AddComponent<Camera>();
                playerCamera.tag = "MainCamera";
            }
            else
            {
                Debug.Log($"[AllTestScene] 메인 카메라 발견: {playerCamera.name}");
            }
        }

        if (mySpawnedCharacter != null)
        {
            Debug.Log("[AllTestScene] 카메라가 캐릭터를 따라 움직입니다.");
            
            // 즉시 카메라 위치 설정 (첫 프레임에 캐릭터 바로 위치)
            Vector3 initialPosition = mySpawnedCharacter.transform.position + cameraOffset;
            playerCamera.transform.position = initialPosition;
            playerCamera.transform.LookAt(mySpawnedCharacter.transform.position);
        }
        else
        {
            Debug.LogWarning("[AllTestScene] 내 캐릭터가 아직 없습니다. Update에서 찾을 때까지 대기합니다.");
        }
    }

    void Update()
    {
        // 내 캐릭터를 아직 못 찾았다면 계속 찾기
        if (mySpawnedCharacter == null)
        {
            // 모든 스폰된 캐릭터 중 내 것이 있는지 확인
            foreach (var kvp in spawnedCharacters)
            {
                if (kvp.Value != null)
                {
                    PhotonView pv = kvp.Value.GetComponent<PhotonView>();
                    if (pv != null && pv.IsMine)
                    {
                        mySpawnedCharacter = kvp.Value;
                        Debug.Log($"[AllTestScene] ✓ 딕셔너리에서 내 캐릭터를 찾았습니다!");
                        
                        // 카메라 즉시 설정
                        if (playerCamera != null)
                        {
                            Vector3 initialPosition = mySpawnedCharacter.transform.position + cameraOffset;
                            playerCamera.transform.position = initialPosition;
                            playerCamera.transform.LookAt(mySpawnedCharacter.transform.position);
                        }
                        
                        break;
                    }
                }
            }

            // 딕셔너리에 없어도 씬에서 찾아보기
            if (mySpawnedCharacter == null)
            {
                PhotonView[] allPhotonViews = FindObjectsOfType<PhotonView>();
                foreach (PhotonView pv in allPhotonViews)
                {
                    if (pv.IsMine && pv.Owner != null)
                    {
                        mySpawnedCharacter = pv.gameObject;
                        spawnedCharacters[pv.Owner.ActorNumber] = mySpawnedCharacter; // 딕셔너리에도 추가
                        Debug.Log($"[AllTestScene] ✓ 씬에서 내 캐릭터를 찾았습니다! (Owner: Actor#{pv.Owner.ActorNumber})");
                        
                        // 카메라 즉시 설정
                        if (playerCamera != null)
                        {
                            Vector3 initialPosition = mySpawnedCharacter.transform.position + cameraOffset;
                            playerCamera.transform.position = initialPosition;
                            playerCamera.transform.LookAt(mySpawnedCharacter.transform.position);
                        }
                        
                        break;
                    }
                }
            }
        }

        // 카메라가 캐릭터를 부드럽게 따라가도록 (턴제 카메라가 아닐 때만)
        if (!useTurnBasedCamera && mySpawnedCharacter != null && playerCamera != null)
        {
            Vector3 targetPosition = mySpawnedCharacter.transform.position + cameraOffset;
            playerCamera.transform.position = Vector3.Lerp(
                playerCamera.transform.position,
                targetPosition,
                Time.deltaTime * 5f // 부드러운 추적
            );
            
            // 카메라가 캐릭터를 바라보도록
            playerCamera.transform.LookAt(mySpawnedCharacter.transform.position);
        }
    }

    // ===================================
    // 8) 게임 준비 완료
    // ===================================

    private void OnGameReady()
    {
        Debug.Log("========== [게임 준비 완료] ==========");
        Debug.Log("양 플레이어가 캐릭터를 가지고 행동 가능합니다.");
        Debug.Log($"내 턴인가: {IsMyTurn()}");
        Debug.Log($"내 캐릭터: {(mySpawnedCharacter != null ? "생성됨" : "없음")}");
        Debug.Log("=============================");
    }

    // ===================================
    // Photon 콜백
    // ===================================

    // 플레이어가 방을 나갔을 때
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"[AllTestScene] 플레이어 퇴장: Actor#{otherPlayer.ActorNumber}");
        // TODO: 게임 종료 또는 계속 진행 로직
    }

    // 마스터 클라이언트가 변경되었을 때
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"[AllTestScene] 마스터 클라이언트 변경: Actor#{newMasterClient.ActorNumber}");
    }
}
