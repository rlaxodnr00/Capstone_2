using UnityEngine;

public sealed class SeedRelay : MonoBehaviour
{
    public static SeedRelay Instance { get; private set; }

    [Tooltip("씬 간 공유할 시드 값 (null이면 아직 생성 안 됨).")]
    public int? CurrentSeed { get; private set; }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public int RequestSeed(bool forceNew = false)
    {
        if (forceNew || CurrentSeed == null)
            CurrentSeed = Random.Range(int.MinValue, int.MaxValue);
        return CurrentSeed.Value;
    }

    public void SetSeed(int value)
    {
        CurrentSeed = value;
    }

    public void ClearSeed()
    {
        CurrentSeed = null;
    }

    public void DisposeRelay()
    {
        Instance = null;
        Destroy(gameObject);
    }
}
