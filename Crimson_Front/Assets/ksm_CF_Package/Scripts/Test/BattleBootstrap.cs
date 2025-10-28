using UnityEngine;

public class BattleBootstrap : MonoBehaviour
{
    [SerializeField] TurnQueueUIManager queue;
    [SerializeField] Sprite war, tank, rogue, archer, mage;

    void Start()
    {
        // 게임 시작 시 등록
        queue.Add_On_Queue("Warrior_A", +1, war);
        queue.Add_On_Queue("Tank_B", -2, tank);
        queue.Add_On_Queue("Rogue_C", +3, rogue);
        queue.Add_On_Queue("Archer_D", -1, archer);
        queue.Add_On_Queue("Mage_E", +2, mage);
        queue.Add_On_Queue("Mage_F", -3, mage);

        // 모드 선택(단순/속도반영)
        queue.SetMode(TurnQueueUIManager.TurnOrderMode.RoundRobin);
        // or queue.SetMode(TurnQueueUIManager.TurnOrderMode.InitiativeTimeline);
    }

    public void OnEndTurnPressed()
    {
        var cur = queue.Get_CurrentId();
        if (cur != null)
            queue.Update_Order(cur);
    }

    public void OnCharacterDied(string id)
    {
        queue.Remove_From_Queue(id);
    }

#if UNITY_EDITOR
    [ContextMenu("DEBUG/TurnEnd")]
    void TurnEnd()
    {
        var cur = queue.Get_CurrentId();
        if (cur != null)
            queue.Update_Order(cur);
    }
    [ContextMenu("DEBUG/FirstCharacterDied")]
    void FirstCharacterDied()
    {
        var cur = queue.Get_CurrentId();
        if (cur != null)
            queue.Remove_From_Queue(cur);
    }
#endif
}

