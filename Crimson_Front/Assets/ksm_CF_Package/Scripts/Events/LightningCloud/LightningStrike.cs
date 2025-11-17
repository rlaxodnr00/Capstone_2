using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(LineRenderer))]
public class LightningStrike : MonoBehaviour
{
    [Header("Shape")]
    public float length = 3.0f;         // 번개 길이 (Y 방향)
    public int segments = 12;           // 굴곡 개수
    public float jaggedness = 0.3f;     // 좌우 굴절 정도
    public float width = 0.1f;          // 선 두께

    [Header("Animation")]
    public int flickerCount = 3;        // 몇 번 깜빡일지
    public float flickerInterval = 0.05f;
    public float lifetime = 0.4f;       // 전체 지속 시간

    [Header("Color")]
    public Color coreColor = Color.white;
    public Color glowColor = new Color(0.7f, 0.8f, 1f);

    private LineRenderer lr;
    private float timer;
    private int flickersDone;
    private bool visible = true;
    private Vector3[] points;

    private void Awake()
    {
        lr = GetComponent<LineRenderer>();
        lr.positionCount = segments;
        lr.startWidth = lr.endWidth = width;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = coreColor;
        lr.numCapVertices = 2;
        lr.useWorldSpace = false;
    }

    private void OnEnable()
    {
        GenerateNewBolt();
    }

    private void Update()
    {
        timer += Time.deltaTime;

        // 깜빡임
        if (timer > flickerInterval && flickersDone < flickerCount)
        {
            visible = !visible;
            lr.enabled = visible;
            if (visible) GenerateNewBolt(); // 다시 그릴 때마다 형태 갱신
            timer = 0f;
            flickersDone++;
        }

        // 생명 끝
        if (flickersDone >= flickerCount && timer > lifetime)
            Destroy(gameObject);
    }

    private void GenerateNewBolt()
    {
        points = new Vector3[segments];
        float segLen = length / (segments - 1);
        float offsetScale = jaggedness;

        for (int i = 0; i < segments; i++)
        {
            float y = -i * segLen;
            float x = Random.Range(-offsetScale, offsetScale);
            points[i] = new Vector3(x, y, 0f);
        }

        lr.SetPositions(points);
    }
}
