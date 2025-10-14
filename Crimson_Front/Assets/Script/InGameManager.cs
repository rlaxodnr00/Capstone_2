using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections.Generic;
using System.Linq;

// InGame 씬의 전체 게임 흐름을 관리합니다.
// 배치 페이즈 → 전투 페이즈 전환을 담당합니다.
public class InGameManager : MonoBehaviourPunCallbacks
{
    // === 게임 페이즈 정의 ===
    public enum GamePhase
    {
        Placement,  // 캐릭터 배치 페이즈
        Battle,     // 전투 페이즈
        Result      // 결과 페이즈
    }

    [Header("Game Phase")]
    public GamePhase currentPhase = GamePhase.Placement;

    [Header("Phase Managers")]
    public InGamePlacementManager placementManager;  // 배치 매니저
    // public InGameBattleManager battleManager;     // 전투 매니저 (추후 구현)

    [Header("Game State")]
    private bool isGameStarted = false;

    void Start()
    {
        Debug.Log($"[InGame] InGame 씬 시작 (ActorNumber: {PhotonNetwork.LocalPlayer.ActorNumber})");
        Debug.Log($"[InGame] 방 이름: {PhotonNetwork.CurrentRoom.Name}, 플레이어 수: {PhotonNetwork.CurrentRoom.PlayerCount}");

        // 배치 페이즈 시작
        StartPlacementPhase();
    }

    // ===================================
    // 배치 페이즈 시작
    // ===================================
    private void StartPlacementPhase()
    {
        currentPhase = GamePhase.Placement;
        Debug.Log("[InGame] 배치 페이즈 시작");

        if (placementManager != null)
        {
            placementManager.StartPlacementPhase();
        }
        else
        {
            Debug.LogError("[InGame] PlacementManager가 할당되지 않았습니다!");
        }
    }

    // 배치 페이즈 완료 시 호출 (PlacementManager에서 호출)
    public void OnPlacementPhaseCompleted()
    {
        Debug.Log("[InGame] 배치 페이즈 완료, 전투 페이즈로 전환");
        StartBattlePhase();
    }

    // ===================================
    // 전투 페이즈 시작
    // ===================================
    private void StartBattlePhase()
    {
        currentPhase = GamePhase.Battle;
        Debug.Log("[InGame] 전투 페이즈 시작");

        // TODO: BattleManager 구현 후 시작
        // if (battleManager != null)
        // {
        //     battleManager.StartBattle();
        // }

        // 임시: 전투 시작 로그
        Debug.Log("[InGame] TODO: 전투 로직 구현 필요");
    }

    // ===================================
    // Photon 콜백
    // ===================================

    // 플레이어가 방을 나갔을 때
    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        Debug.Log($"[InGame] 플레이어 퇴장: Actor#{otherPlayer.ActorNumber} ({otherPlayer.NickName})");
        // TODO: 게임 종료 또는 계속 진행 로직
    }

    // 마스터 클라이언트가 변경되었을 때
    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        Debug.Log($"[InGame] 마스터 클라이언트 변경: Actor#{newMasterClient.ActorNumber}");
        // TODO: 새 마스터가 게임 상태 관리
    }
}
