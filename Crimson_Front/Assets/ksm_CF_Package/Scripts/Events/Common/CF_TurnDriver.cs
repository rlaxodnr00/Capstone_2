using System.Collections.Generic;
using UnityEngine;

public class CF_TurnDriver : MonoBehaviour {
    public CF_EventManager eventManager;
    public List<HazardEventDef> demoEvents;
    public int currentTurn = 0;

    private void Start() {
        // 비활성 오브젝트까지 포함해 첫 번째 발견을 찾습니다.
    if (eventManager == null)
        eventManager = FindFirstObjectByType<CF_EventManager>(FindObjectsInactive.Include);

        foreach (var def in demoEvents) eventManager.Schedule(def);
        StepTurn();
    }

    private void Update() {
        if (Input.GetKeyDown(KeyCode.Space)) StepTurn();
    }

    public void StepTurn() {
        currentTurn++;
        Debug.Log($"==== TURN {currentTurn} ====");
        eventManager.OnTurnStart(currentTurn);
    }
}
