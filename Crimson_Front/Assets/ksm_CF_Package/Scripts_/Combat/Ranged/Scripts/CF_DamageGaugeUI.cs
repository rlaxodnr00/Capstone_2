using UnityEngine;
using UnityEngine.UI;

public class CF_DamageGaugeUI : MonoBehaviour
{
    [SerializeField] Slider swing;          // 0~1 왕복
    [SerializeField] float speed = 1.5f;    // 초당 이동 속도
    [Header("Zones 0~1")]
    [SerializeField] Vector2 poor = new Vector2(0.00f, 0.25f);
    [SerializeField] Vector2 good = new Vector2(0.25f, 0.70f);
    [SerializeField] Vector2 perfect = new Vector2(0.70f, 1.00f);
    [SerializeField] Button confirmButton;

    bool running; float dir = 1f;
    public System.Action<float, string> onLocked; // (multiplier, label)

    void Awake()
    {
        if (swing != null)
        {
            swing.interactable = false;
            var nav = swing.navigation;
            nav.mode = Navigation.Mode.None;
            swing.navigation = nav;
        }
        Hide();
    }

    void Update()
    {
        if (!running || swing == null) return;
        float v = swing.value + dir * speed * Time.deltaTime;
        if (v >= 1f) { v = 1f; dir = -1f; }
        else if (v <= 0f) { v = 0f; dir = 1f; }
        swing.value = v;
    }

    public void StartGauge()
    {
        gameObject.SetActive(true);
        running = true; dir = 1f;
        if (swing != null) swing.value = 0f;
        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(Lock);
            confirmButton.gameObject.SetActive(true);
            confirmButton.interactable = true;
        }
    }

    public void Hide()
    {
        gameObject.SetActive(false);
        running = false;
        if (confirmButton != null)
        {
            confirmButton.interactable = false;
            confirmButton.gameObject.SetActive(false);
        }
    }
    
    void Lock()
    {
        running = false;
        float x = swing != null ? swing.value : 0f;
        float mult; string tag;
        if (x >= poor.x && x <= poor.y) { mult = 0.50f; tag = "Poor"; }
        else if (x >= good.x && x <= good.y) { mult = 0.75f; tag = "Good"; }
        else if (x >= perfect.x && x <= perfect.y) { mult = 1.00f; tag = "Perfect"; }
        else { mult = 0.50f; tag = "Miss"; }
        Debug.Log($"Damage confirmed: {tag} (x{mult:F2})");
        onLocked?.Invoke(mult, tag);
    }
}
