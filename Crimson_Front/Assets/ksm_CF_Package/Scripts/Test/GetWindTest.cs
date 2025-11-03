using UnityEngine;

/// <summary>
/// 테스트용 스크립트: 좌우 화살표 입력으로 현재 바람 상태와 AP 보정을 로그로 확인합니다.
/// </summary>
public class GetWindTest : MonoBehaviour
{
    [Tooltip("바람이 없을 때 한 타일 이동에 필요한 기본 AP")]
    public float baseApCost = 4f;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            LogWindResult(Vector2.right, "오른쪽");
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow))
        {
            LogWindResult(Vector2.left, "왼쪽");
        }
    }

    private void LogWindResult(Vector2 moveDir, string moveLabel)
    {
        var state = GlobalWindService.Current;
        if (!state.HasValue)
        {
            Debug.Log($"[WindTest] 바람 없음 | 입력: {moveLabel} | AP {baseApCost:F2} (변동 없음)");
            return;
        }

        float multiplier = state.Value.EvaluateMultiplier(moveDir);
        float adjustedCost = baseApCost * multiplier;

        Vector2 windDir = state.Value.direction;
        string windLabel = $"({windDir.x:F2}, {windDir.y:F2})";
        string relation = DescribeRelation(windDir, moveDir);

        Debug.Log(
            $"[WindTest] 바람 방향 {windLabel} | 입력: {moveLabel} | 관계: {relation} | 기본 AP {baseApCost:F2} → 보정 AP {adjustedCost:F2} (배율 {multiplier:F2})");
    }

    private string DescribeRelation(Vector2 windDir, Vector2 moveDir)
    {
        bool windRight = Approximately(windDir, Vector2.right);
        bool windLeft = Approximately(windDir, Vector2.left);

        if (windRight)
        {
            if (Approximately(moveDir, Vector2.right))
                return "순풍 → AP 감소";
            if (Approximately(moveDir, Vector2.left))
                return "역풍 → AP 증가";
        }
        else if (windLeft)
        {
            if (Approximately(moveDir, Vector2.left))
                return "순풍 → AP 감소";
            if (Approximately(moveDir, Vector2.right))
                return "역풍 → AP 증가";
        }

        // 횡스크롤이지만 일반적인 메시지도 제공
        float dot = Vector2.Dot(moveDir.normalized, windDir.normalized);
        if (dot > 0.1f) return "순풍(동일 방향)";
        if (dot < -0.1f) return "역풍(반대 방향)";
        return "측풍 또는 미약";
    }

    private bool Approximately(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) < 0.01f && Mathf.Abs(a.y - b.y) < 0.01f;
    }
}
