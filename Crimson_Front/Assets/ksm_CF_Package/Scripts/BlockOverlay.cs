using UnityEngine;

public class BlockOverlay : MonoBehaviour
{
    [SerializeField] private CanvasGroup blockerCanvas;

    void OnEnable()
    {
        TryRegister();
        RefreshState();
    }

    void OnDisable()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnStarted -= HandleTurnStarted;
            TurnManager.Instance.OnGameEnded -= HandleGameEnded;
        }
    }

    void Update()
    {
        if (TurnManager.Instance == null) return;
        // 네트워크 동기화 지연 대비
        if (!TurnManager.Instance.IsLocalPlayersTurn() && !blockerCanvas.gameObject.activeSelf)
            SetBlocked(true);
    }

    private void TryRegister()
    {
        if (TurnManager.Instance == null) return;
        TurnManager.Instance.OnTurnStarted += HandleTurnStarted;
        TurnManager.Instance.OnGameEnded += HandleGameEnded;
    }

    private void HandleTurnStarted(GameObject currentCharacter)
    {
        SetBlocked(!TurnManager.Instance.IsLocalPlayersTurn());
    }

    private void HandleGameEnded(TurnManager.GameResult _)
    {
        SetBlocked(false);
    }

    private void RefreshState()
    {
        bool shouldBlock = TurnManager.Instance != null && !TurnManager.Instance.IsLocalPlayersTurn();
        SetBlocked(shouldBlock);
    }

    private void SetBlocked(bool block)
    {
        blockerCanvas.gameObject.SetActive(block);
        blockerCanvas.alpha = block ? 0.5f : 0f;
        blockerCanvas.blocksRaycasts = block;
        blockerCanvas.interactable = block;
    }
}
