using UnityEngine;

// 미사용 수정 안함

public class DestroyAfterAnimation : MonoBehaviour
{
    public float DestroyTime = 0.8f;

    void Start()
    {
        Destroy(gameObject, DestroyTime);
    }
}
