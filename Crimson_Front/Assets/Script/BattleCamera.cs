using UnityEngine;
using UnityEngine.Tilemaps;

/// <summar/// BattleManager에 의해 동작하여 현재 턴 캐릭터를 추적하는 카메라 컨트롤러입니다.
/// </summary>
public class BattleCamera : MonoBehaviour
{
    [Header("카메라 이동 설정")]
    [SerializeField] private float cameraSmoothSpeed = 2f;
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 0f, -10f);

    [Header("전경(전체 맵) 시점 설정")]
    [SerializeField] private float overviewPadding = 0f; // 전경 시 화면 양끝 여백 (없음이 기본)
    [SerializeField] private Transform mapRoot;          // 맵 오브젝트 루트(선택). 없으면 Tilemap을 전체 검색
    [SerializeField] private Collider2D mapBoundsCollider; // Bounds를 직접 제공할 Collider2D(선택)

    private Camera targetCamera;
    private TurnManager turnManager;
    private Transform currentTarget;
    private Transform pendingFollowTarget;

    private bool isOverview;
    private Bounds overviewBounds;
    private float followOrthoSize;

    private void Awake()
    {
        targetCamera = GetComponent<Camera>() ?? Camera.main;

        if (targetCamera == null)
        {
            Debug.LogWarning("[BattleCamera] 카메라를 찾을 수 없습니다.");
        }
        else
        {
            followOrthoSize = targetCamera.orthographicSize;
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
        pendingFollowTarget = null;
    }

    private void HandleTurnStarted(GameObject character)
    {
        pendingFollowTarget = character != null ? character.transform : null;
        if (!isOverview)
        {
            currentTarget = pendingFollowTarget;
        }
    }

    /// <summary>
    /// 카메라 추적 대상을 직접 설정합니다.
    /// </summary>
    /// <param name="newTarget">새로운 추적 대상 Transform</param>
    public void SetTarget(Transform newTarget)
    {
        pendingFollowTarget = newTarget;
        if (!isOverview)
        {
            currentTarget = pendingFollowTarget;
        }
    }

    /// <summary>
    /// 맵 전체를 보는 전경 시점 토글 (클라이언트 로컬 전용).
    /// </summary>
    public void ToggleOverview()
    {
        isOverview = !isOverview;

        if (isOverview)
        {
            if (!TryBuildOverviewBounds(out overviewBounds))
            {
                Debug.LogWarning("[BattleCamera] 전경 시점을 계산할 맵 Bounds를 찾을 수 없습니다.");
                isOverview = false;
                return;
            }

            if (targetCamera != null)
            {
                followOrthoSize = targetCamera.orthographicSize;
            }
        }
        else
        {
            if (targetCamera != null)
            {
                targetCamera.orthographicSize = followOrthoSize;
            }

            if (pendingFollowTarget != null)
            {
                currentTarget = pendingFollowTarget;
            }
        }
    }

    /// <summary>
    /// 맵 Bounds를 계산해 전경용 Bounds로 반환한다.
    /// </summary>
    private bool TryBuildOverviewBounds(out Bounds bounds)
    {
        // 1순위: 직접 지정된 Collider2D Bounds
        if (mapBoundsCollider != null)
        {
            bounds = mapBoundsCollider.bounds;
            return true;
        }

        // 2순위: 지정된 루트 또는 씬 전체의 Tilemap Bounds 합산
        var tilemaps = mapRoot != null
            ? mapRoot.GetComponentsInChildren<Tilemap>(includeInactive: false)
            : FindObjectsOfType<Tilemap>();

        Bounds? combined = null;
        foreach (var tm in tilemaps)
        {
            if (tm.localBounds.size.sqrMagnitude <= 0f)
            {
                continue;
            }

            Bounds worldBounds = GetWorldBounds(tm);
            if (combined == null)
            {
                combined = worldBounds;
            }
            else
            {
                Bounds c = combined.Value;
                c.Encapsulate(worldBounds);
                combined = c;
            }
        }

        if (combined != null)
        {
            bounds = combined.Value;
            return true;
        }

        bounds = default;
        return false;
    }

    private static Bounds GetWorldBounds(Tilemap tilemap)
    {
        Bounds local = tilemap.localBounds;
        Vector3 worldCenter = tilemap.transform.TransformPoint(local.center);
        Vector3 worldSize = Vector3.Scale(local.size, tilemap.transform.lossyScale);
        return new Bounds(worldCenter, worldSize);
    }

    private static float CalculateOverviewSize(Bounds bounds, float aspect, float padding)
    {
        // 가로/세로가 화면에 모두 맞도록 직교 사이즈 계산
        float sizeX = bounds.extents.x / Mathf.Max(aspect, 0.0001f);
        float sizeY = bounds.extents.y;
        return Mathf.Max(sizeX, sizeY) + padding;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            return;
        }

        if (isOverview)
        {
            if (!TryBuildOverviewBounds(out overviewBounds))
            {
                Debug.LogWarning("[BattleCamera] 전경 시점을 계산할 맵 Bounds를 찾을 수 없습니다.");
                isOverview = false;
                if (pendingFollowTarget != null)
                {
                    currentTarget = pendingFollowTarget;
                }
                return;
            }

            Vector3 overviewTargetPos = new Vector3(
                overviewBounds.center.x,
                overviewBounds.center.y,
                cameraOffset.z
            );

            targetCamera.transform.position = Vector3.Lerp(
                targetCamera.transform.position,
                overviewTargetPos,
                cameraSmoothSpeed * Time.deltaTime
            );

            float desiredSize = CalculateOverviewSize(overviewBounds, targetCamera.aspect, overviewPadding);
targetCamera.transform.position = Vector3.Lerp(
                targetCamera.transform.position,
                overviewTargetPos,
                cameraSmoothSpeed * Time.deltaTime
            );

                    // 전경을 유지할 수 없으므로 즉시 추적 모드로 복귀
            targetCamera.orthographicSize = Mathf.Lerp(
                targetCamera.orthographicSize,
                desiredSize,
                cameraSmoothSpeed * Time.deltaTime
            );
            return;
        }

        if (currentTarget == null)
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
