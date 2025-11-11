using UnityEngine;

public class DestroyAfterAnimation : MonoBehaviour
{
    public float DestroyTime = 0.8f;

    void Start()
    {
        Destroy(gameObject, DestroyTime);
    }
}
