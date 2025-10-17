using UnityEngine;

public class CFPowerUI : MonoBehaviour
{
    public RectTransform track;   // 트랙(부모)
    public RectTransform marker;  // 움직이는 표시자
    public float speed = 1.5f;    // 왕복 속도

    float t; // 0..1

    void Update()
    {
        // 1) 0..1 왕복 값
        t = Mathf.PingPong(Time.unscaledTime * speed, 1f);

        // 2) 트랙의 가시 너비/마커 반폭 계산
        float trackW = track.rect.width;             // 전체 너비
        float halfTrack = trackW * 0.5f;             // 반쪽
        float halfMarker = marker.rect.width * 0.5f; // 마커 반폭

        // 3) 실제 이동 범위(좌/우 끝에서 마커 반폭만큼 안쪽으로)
        float minX = -halfTrack + halfMarker;
        float maxX =  halfTrack - halfMarker;

        // 4) 보간해서 위치 적용
        float x = Mathf.Lerp(minX, maxX, t);
        marker.anchoredPosition = new Vector2(x, marker.anchoredPosition.y);
    }

    // 중앙(0.5)에 가까울수록 1.0, 가장자리로 갈수록 0.5 예시
    public float SampleMultiplier()
    {
        float norm = Mathf.InverseLerp(-track.rect.width * 0.5f, track.rect.width * 0.5f, marker.anchoredPosition.x);
        float d = Mathf.Abs(norm - 0.5f) / 0.5f; // 0(center)~1(edge)
        return Mathf.Lerp(1f, 0.5f, d);
    }
}
