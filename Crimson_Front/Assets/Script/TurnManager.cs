using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// 속도 기반 턴 시스템을 관리합니다.
/// </summary>
public class TurnManager : MonoBehaviourPunCallbacks
{
    public static TurnManager Instance { get; private set; }

    [Header("Turn Settings")]
    [SerializeField] private float turnDurationSeconds = 30f;
    [SerializeField] private float timerUpdateInterval = 0.25f;

    [Header("Debug")]
    [SerializeField] private bool enableVerboseLogging = true;

    private const string LogPrefix = "[TurnManager]";
    private const string PropCurrentTurnView = "CurrentTurnView";
    private const string PropCurrentTurnEndTime = "CurrentTurnEnds";

    private readonly Queue<TurnEntry> turnQueue = new();
    private readonly List<GameObject> battleCharacters = new();

    private PhotonView currentTurnView;
    private GameObject currentTurnCharacter;
    private int currentTurnViewId = -1;

    public event Action<GameObject> OnTurnStarted;
    public event Action<float, float> OnTurnTimerChanged;

    private bool turnOrderInitialized;
    private double currentTurnEndTime = -1;
    private float nextTimerBroadcastTime;
    

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"{LogPrefix} 중복 인스턴스가 감지되어 새로운 오브젝트를 제거합니다.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Log(string message)
    {
        Debug.Log($"{LogPrefix} {message}");
    }

    private void LogVerbose(string message)
    {
        if (!enableVerboseLogging)
        {
            return;
        }

        Log(message);
    }

    public void StartBattle(List<GameObject> allCharacters)
    {
        battleCharacters.Clear();
        battleCharacters.AddRange(allCharacters.Where(go => go != null));

        Log($"전투 시작: 총 {battleCharacters.Count}개의 캐릭터");

        if (enableVerboseLogging)
        {
            for (int i = 0; i < battleCharacters.Count; i++)
            {
                GameObject character = battleCharacters[i];
                PhotonView view = character != null ? character.GetComponent<PhotonView>() : null;
                LogVerbose($" - 캐릭터[{i}] {character?.name ?? "NULL"} / ViewID {(view != null ? view.ViewID.ToString() : "N/A")}");
            }
        }

        turnOrderInitialized = false;

        if (PhotonNetwork.IsMasterClient)
        {
            CalculateTurnOrder();
            StartNextTurn();
        }
    }

    public void RecalculateTurnOrder()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("RecalculateTurnOrder는 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        CalculateTurnOrder();
    }

    private void CalculateTurnOrder()
    {
        turnQueue.Clear();

        LogVerbose("턴 순서를 재계산합니다.");

        foreach (GameObject character in battleCharacters)
        {
            if (character == null)
            {
                LogVerbose(" - NULL 캐릭터는 턴에 포함되지 않습니다.");
                continue;
            }

            PhotonView view = character.GetComponent<PhotonView>();
            if (view == null)
            {
                Log($"PhotonView가 없는 캐릭터는 턴 순서에 포함되지 않습니다: {character.name}");
                continue;
            }

            float speed = UnityEngine.Random.Range(5f, 15f); // TODO: 실제 속도 스탯 기반으로 변경

            turnQueue.Enqueue(new TurnEntry
            {
                Character = character,
                View = view,
                Speed = speed
            });
        }

        if (turnQueue.Count == 0)
        {
            Log("턴 큐가 비었습니다. 캐릭터가 스폰되었는지 확인하세요.");
            return;
        }

        // 속도 내림차순으로 정렬
        List<TurnEntry> sorted = turnQueue.OrderByDescending(entry => entry.Speed).ToList();

        turnQueue.Clear();
        foreach (TurnEntry entry in sorted)
        {
            turnQueue.Enqueue(entry);
            Log($"턴 순서 등록: {entry.View.ViewID} ({entry.Character.name}) - Speed {entry.Speed:F1}");
        }

        turnOrderInitialized = true;
        LogVerbose($"턴 순서 초기화 완료 - 큐 크기: {turnQueue.Count}");
    }

    public void StartNextTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("StartNextTurn은 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        if (!turnOrderInitialized || turnQueue.Count == 0)
        {
            LogVerbose("턴 큐가 초기화되지 않아 재계산을 시도합니다.");
            CalculateTurnOrder();
        }

        if (turnQueue.Count == 0)
        {
            Log("턴 큐가 여전히 비었습니다. 턴을 시작할 수 없습니다.");
            return;
        }

        LogVerbose($"다음 턴 시작 - 남은 큐 크기: {turnQueue.Count}");

        TurnEntry entry = turnQueue.Dequeue();

        // 사용한 엔트리는 큐 끝에 재등록하여 순환
        turnQueue.Enqueue(entry);

        BroadcastCurrentTurn(entry);
    }

    private void BroadcastCurrentTurn(TurnEntry entry)
    {
        currentTurnCharacter = entry.Character;
        currentTurnView = entry.View;
        currentTurnViewId = entry.View.ViewID;

        double endTime = PhotonNetwork.Time + turnDurationSeconds;
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;

        Hashtable props = new Hashtable
        {
            { PropCurrentTurnView, currentTurnViewId },
            { PropCurrentTurnEndTime, endTime }
        };

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);
        Log($"현재 턴 ViewID: {currentTurnViewId}, 종료 예정 시각(Photon 시간): {endTime:F3}, 남은 시간(초): {turnDurationSeconds:F1}");
        NotifyTimerChanged();
    }

    public void EndTurn()
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            Log("EndTurn은 마스터 클라이언트만 호출할 수 있습니다.");
            return;
        }

        LogVerbose("EndTurn 호출됨 - 다음 턴으로 넘어갑니다.");
        currentTurnEndTime = -1;
        NotifyTimerChanged();

        StartNextTurn();
    }

    public void RequestEndTurn()
    {
        if (!IsLocalPlayersTurn())
        {
            LogVerbose("RequestEndTurn 호출 - 현재 로컬 플레이어의 턴이 아닙니다.");
            return;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            EndTurn();
            return;
        }

        if (photonView == null)
        {
            Log("PhotonView를 찾을 수 없어 턴 종료 요청을 전송할 수 없습니다.");
            return;
        }

        LogVerbose($"턴 종료 요청을 마스터 클라이언트에게 전송합니다. 요청자 Actor#{PhotonNetwork.LocalPlayer?.ActorNumber ?? -1}");
        photonView.RPC(nameof(RPC_RequestEndTurn), RpcTarget.MasterClient, PhotonNetwork.LocalPlayer.ActorNumber);
    }

    [PunRPC]
    private void RPC_RequestEndTurn(int requestingActorNumber, PhotonMessageInfo messageInfo)
    {
        if (!PhotonNetwork.IsMasterClient)
        {
            return;
        }

        if (currentTurnView == null)
        {
            Log($"턴 종료 요청을 수신했지만 currentTurnView가 null입니다. 요청자 Actor#{requestingActorNumber}");
            return;
        }

        if (currentTurnView.OwnerActorNr != requestingActorNumber)
        {
            Log($"턴 종료 요청을 무시합니다. 요청자 Actor#{requestingActorNumber}, 현재 턴 소유자 Actor#{currentTurnView.OwnerActorNr}, 송신자 Actor#{messageInfo.Sender?.ActorNumber ?? -1}");
            return;
        }

        LogVerbose($"턴 종료 요청 수락 - 요청자 Actor#{requestingActorNumber}, 송신자 Actor#{messageInfo.Sender?.ActorNumber ?? -1}");
        EndTurn();
    }

    public bool IsLocalPlayersTurn()
    {
        if (currentTurnView == null)
        {
            LogVerbose("IsLocalPlayersTurn 호출 - currentTurnView가 null입니다.");
        }

        if (currentTurnView == null)
        {
            return false;
        }

        return currentTurnView.IsMine;
    }

    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        bool turnViewChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnView);
        bool endTimeChanged = propertiesThatChanged.ContainsKey(PropCurrentTurnEndTime);

        if (!turnViewChanged && !endTimeChanged)
        {
            return;
        }

        if (turnViewChanged)
        {
            int viewId = (int)propertiesThatChanged[PropCurrentTurnView];
            LogVerbose($"룸 프로퍼티 업데이트 - CurrentTurnView: {viewId}");
            ResolveCurrentTurn(viewId);
        }

        if (endTimeChanged)
        {
            double endTime = Convert.ToDouble(propertiesThatChanged[PropCurrentTurnEndTime]);
            LogVerbose($"룸 프로퍼티 업데이트 - CurrentTurnEnds: {endTime:F3}");
            ResolveCurrentTurnEndTime(endTime);
        }
    }

    private void ResolveCurrentTurn(int viewId)
    {
        currentTurnViewId = viewId;

        if (viewId <= 0)
        {
            currentTurnView = null;
            currentTurnCharacter = null;
            currentTurnEndTime = -1;
            NotifyTimerChanged();
            return;
        }

        PhotonView view = PhotonView.Find(viewId);
        if (view == null)
        {
            StartCoroutine(WaitForViewResolution(viewId));
            return;
        }

        UpdateCurrentTurn(view);
    }

    private IEnumerator WaitForViewResolution(int viewId)
    {
        float timeout = 3f;
        float elapsed = 0f;

        while (elapsed < timeout)
        {
            PhotonView view = PhotonView.Find(viewId);
            if (view != null)
            {
                UpdateCurrentTurn(view);
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        Log($"ViewID {viewId}를 찾을 수 없습니다. 캐릭터 스폰 상태를 확인하세요.");
    }

    private void UpdateCurrentTurn(PhotonView view)
    {
        currentTurnView = view;
        currentTurnCharacter = view.gameObject;
        Log($"턴 시작: ViewID {view.ViewID}, 소유자 Actor#{view.OwnerActorNr}");
        OnTurnStarted?.Invoke(currentTurnCharacter);
        NotifyTimerChanged();
    }

    private void ResolveCurrentTurnEndTime(double endTime)
    {
        currentTurnEndTime = endTime;
        nextTimerBroadcastTime = 0f;
        LogVerbose($"턴 종료 예정 시각 업데이트: {endTime:F3}, 남은 시간(초): {GetRemainingTurnTime():F2}");
        NotifyTimerChanged();
    }

    private void Update()
    {
        if (currentTurnEndTime <= 0 || currentTurnView == null)
        {
            return;
        }

        float remaining = Mathf.Max(0f, GetRemainingTurnTime());

        if (Time.unscaledTime >= nextTimerBroadcastTime)
        {
            NotifyTimerChanged();
            nextTimerBroadcastTime = Time.unscaledTime + timerUpdateInterval;
        }

        if (PhotonNetwork.IsMasterClient && remaining <= 0f)
        {
            Log("턴 제한 시간이 만료되어 자동으로 다음 턴을 시작합니다.");
            currentTurnEndTime = -1;
            NotifyTimerChanged();
            StartNextTurn();
        }
    }

    public float GetRemainingTurnTime()
    {
        if (currentTurnEndTime <= 0)
        {
            return 0f;
        }

        double remaining = currentTurnEndTime - PhotonNetwork.Time;
        return remaining > 0 ? (float)remaining : 0f;
    }

    public float GetTurnDurationSeconds()
    {
        return turnDurationSeconds;
    }

    private void NotifyTimerChanged()
    {
        if (OnTurnTimerChanged == null)
        {
            return;
        }

        float remaining = Mathf.Max(0f, GetRemainingTurnTime());
        OnTurnTimerChanged.Invoke(remaining, turnDurationSeconds);
    }

    private class TurnEntry
    {
        public GameObject Character;
        public PhotonView View;
        public float Speed;
    }
}

