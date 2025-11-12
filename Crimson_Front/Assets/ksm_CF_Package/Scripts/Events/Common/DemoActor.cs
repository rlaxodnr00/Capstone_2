using UnityEngine;

public class DemoActor : MonoBehaviour, IBattleActor {
    public int hp = 100;
    public Vector2 Position => transform.position;

    public void ApplyDamage(DamageProfile damage) {
        hp -= Mathf.Max(0, damage.amount);
        Debug.Log($"[DemoActor] {name} took {damage.amount} {damage.type}, HP={hp}");
    }
}
