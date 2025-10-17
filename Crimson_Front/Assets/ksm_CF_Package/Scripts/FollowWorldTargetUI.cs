using UnityEngine;
using UnityEngine.UI;

public class FollowWorldTargetUI : MonoBehaviour
{
    public Transform target;           // 캐릭터 머리 위 앵커
    public Vector3 worldOffset;        // (0,0.8f,0) 등 미세 조정
    public RectTransform canvasRect;   // 상위 캔버스 RectTransform
    public Camera cam;                 // 메인 카메라
    public RectTransform self;         // 이 패널 RectTransform
    public Vector2 screenOffset;       // 스크린에서 픽셀 오프셋 (예: (0, 40))

    void Reset(){
        self = transform as RectTransform;
        cam = Camera.main;
        canvasRect = GetComponentInParent<Canvas>().transform as RectTransform;
    }

    void LateUpdate()
    {
        if (!target || !cam || !canvasRect) return;

        // 1) 월드→스크린
        Vector3 sp = cam.WorldToScreenPoint(target.position + worldOffset);

        // 뒤쪽(화면 뒤)일 때 숨김
        bool behind = sp.z < 0f;
        self.gameObject.SetActive(!behind);
        if (behind) return;

        // 2) 스크린→캔버스 로컬
        Vector2 localPos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, sp, cam, out localPos);

        // 3) 패널 위치 적용 + 오프셋
        self.anchoredPosition = localPos + screenOffset;

        // 4) 화면 밖으로 삐져나가지 않게 클램프(옵션)
        Vector2 half = canvasRect.rect.size * 0.5f;
        Vector2 size = self.rect.size;
        Vector2 p = self.anchoredPosition;
        p.x = Mathf.Clamp(p.x, -half.x + size.x * 0.5f, half.x - size.x * 0.5f);
        p.y = Mathf.Clamp(p.y, -half.y + size.y * 0.5f, half.y - size.y * 0.5f);
        self.anchoredPosition = p;

        // Debug.Log(sp);
        // Debug.Log(localPos);
    }
}
