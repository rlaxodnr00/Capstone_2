using UnityEngine;

public enum HazardTrigger { Turn, TileEnter, Global }

[System.Serializable]
public struct DamageProfile {
    public int amount;     // 양수=피해, 필요 시 음수로 회복
    public string type;    // "Lightning", "Physical" 등
}

[System.Serializable]
public struct EventParams {
    public float f1, f2, f3;
    public int i1, i2, i3;
    public string s1, s2;
}

[CreateAssetMenu(menuName = "CF/Events/HazardEventDef", fileName = "NewHazardEvent")]
public class HazardEventDef : ScriptableObject {
    [Header("Identity")]
    public string eventId = "UnnamedEvent";
    public Sprite icon;

    [Header("Schedule")]
    public int startTurn = 1;
    public int durationTurns = 1;
    public HazardTrigger trigger = HazardTrigger.Turn;

    [Header("Placement / Shape")]
    public Vector2 worldPos;
    public float areaRadius = 1.0f;
    public float yThreshold = 0f;

    [Header("Effect")]
    public DamageProfile damage;
    public EventParams p;

    [Header("Runtime Binding")]
    [Tooltip("ICombatEvent를 구현한 컴포넌트를 가진 프리팹(없으면 NoOpEvent로 대체).")]
    public GameObject eventHandlerPrefab;
}
