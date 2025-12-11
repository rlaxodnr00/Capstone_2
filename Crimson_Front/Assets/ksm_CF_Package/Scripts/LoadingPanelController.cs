using System.Collections;
using TMPro;
using UnityEngine;

public class LoadingPanelController : MonoBehaviour
{
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private TextMeshProUGUI loadingText;
    [SerializeField] private string[] loadingMessages =
    {
        "Loading",
        "Loading .",
        "Loading . .",
        "Loading . . .",
        "Loading . . . .",
        "Loading . . . . ."
    };
    [SerializeField] private float messageIntervalSeconds = 1.5f;
    [SerializeField] private bool shuffleMessages;

    private BattleManager battleManager;
    private Coroutine messageRoutine;

    private void Awake()
    {
        if (!battleManager) battleManager = BattleManager.Instance;
        if (battleManager == null || loadingPanel == null) return;

        loadingPanel.SetActive(true);
        StartMessageLoop();
        battleManager.OnBattleStateChanged += HandleStateChanged;
    }

    private void OnDestroy()
    {
        if (battleManager != null)
            battleManager.OnBattleStateChanged -= HandleStateChanged;

        StopMessageLoop();
    }

    private void HandleStateChanged(BattleManager.BattleState state)
    {
        if (state == BattleManager.BattleState.BattleInProgress)
        {
            StopMessageLoop();
            loadingPanel.SetActive(false);
        }
    }

    private void StartMessageLoop()
    {
        if (loadingText == null)
        {
            Debug.LogWarning("LoadingPanelController: Missing TMP text reference.");
            return;
        }

        if (loadingMessages == null || loadingMessages.Length == 0)
        {
            loadingMessages = new[] { "Loading..." };
        }

        if (messageIntervalSeconds <= 0f)
        {
            messageIntervalSeconds = 1f;
        }

        if (shuffleMessages && loadingMessages.Length > 1)
        {
            ShuffleMessages();
        }

        messageRoutine ??= StartCoroutine(RotateMessages());
    }

    private void StopMessageLoop()
    {
        if (messageRoutine != null)
        {
            StopCoroutine(messageRoutine);
            messageRoutine = null;
        }
    }

    private IEnumerator RotateMessages()
    {
        int index = 0;

        while (true)
        {
            if (loadingPanel != null && !loadingPanel.activeInHierarchy)
            {
                yield break;
            }

            loadingText.text = loadingMessages[index];
            index = (index + 1) % loadingMessages.Length;
            yield return new WaitForSeconds(messageIntervalSeconds);
        }
    }

    private void ShuffleMessages()
    {
        for (int i = loadingMessages.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (loadingMessages[i], loadingMessages[j]) = (loadingMessages[j], loadingMessages[i]);
        }
    }
}
