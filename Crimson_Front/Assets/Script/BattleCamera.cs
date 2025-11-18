using UnityEngine;

/// <summary>
/// 턴 매니저와 연동하여 현재 턴 캐릭터를 추적하는 카메라 컨트롤러입니다.
/// </summary>
public class BattleCamera : MonoBehaviour
{
    [Header("카메라 이동 설정")]
    [SerializeField] private float cameraSmoothSpeed = 2f;
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 0f, -10f);

    private Camera targetCamera;
    private TurnManager turnManager;
    private Transform currentTarget;

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera == null)
        {
            Debug.LogWarning("[BattleCamera] 카메라를 찾을 수 없습니다.");
        }
    }

    private void OnEnable()
    {
        if (turnManager != null)
        {
            turnManager.OnTurnStarted += HandleTurnStarted;
        }
    }

    private void OnDisable()
    {
        if (turnManager != null)
        {
            turnManager.OnTurnStarted -= HandleTurnStarted;
        }
    }

    public void RegisterTurnManager(TurnManager manager)
    {
        if (turnManager == manager)
        {
            return;
        }

        if (turnManager != null)
        {
            turnManager.OnTurnStarted -= HandleTurnStarted;
        }

        turnManager = manager;

        if (isActiveAndEnabled && turnManager != null)
        {
            turnManager.OnTurnStarted += HandleTurnStarted;
        }
    }

    public void UnregisterTurnManager(TurnManager manager)
    {
        if (turnManager != manager)
        {
            return;
        }

        if (turnManager != null)
        {
            turnManager.OnTurnStarted -= HandleTurnStarted;
        }

        turnManager = null;
        currentTarget = null;
    }

    private void HandleTurnStarted(GameObject character)
    {
        currentTarget = character != null ? character.transform : null;
    }

    /// <summary>
    /// 카메라가 추적할 대상을 직접 설정합니다.
    /// </summary>
    /// <param name="newTarget">새로운 추적 대상 Transform</param>
    public void SetTarget(Transform newTarget)
    {
        currentTarget = newTarget;
    }

    private void LateUpdate()
    {
        if (targetCamera == null || currentTarget == null)
        {
            return;
        }

        Vector3 targetPosition = currentTarget.position + cameraOffset;
        targetCamera.transform.position = Vector3.Lerp(
            targetCamera.transform.position,
            targetPosition,
            cameraSmoothSpeed * Time.deltaTime
        );
    }
}
