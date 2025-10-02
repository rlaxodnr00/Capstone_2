// PeasantSkillAttack.cs (핵심만, 로그 포함)
using UnityEngine;

public class PeasantSkillAttack : MonoBehaviour, ICharacterSkill
{
    public enum PeasantSkillType { MultiShot = 0, SnipeShot = 1 }

    [Header("공통")]
    public GameObject arrowPrefab;
    public Transform firePoint;

    [Header("수치")]
    public float shootForce = 12f;
    public float upwardBias = 2f;
    public float arrowLife  = 5f;

    [Header("상태")]
    public PeasantSkillType currentSkill = PeasantSkillType.MultiShot;
    public bool skillActive = false;

    private float lastFireTime = -999f;
    private const float minFireInterval = 0.08f;

    private void Awake()
    {
        if (!firePoint)
        {
            var t = transform.Find("FirePoint");
            if (t) firePoint = t;
        }
    }

    public void ToggleSkill(int skillIndex)
    {
        var next = (PeasantSkillType)skillIndex;
        if (skillActive && currentSkill == next)
        {
            skillActive = false;
            Debug.Log($"[Skill] Cancel {next}");
        }
        else
        {
            currentSkill = next;
            skillActive = true;
            Debug.Log($"[Skill] Ready {next}");
        }
    }

    public void OnSkillShoot()
    {
        if (Time.time - lastFireTime < minFireInterval) return;
        lastFireTime = Time.time;

        if (!arrowPrefab || !firePoint)
        {
            Debug.LogWarning("[Skill] arrowPrefab or firePoint is null!");
            return;
        }

        if (skillActive)
        {
            Debug.Log($"[Skill] SHOOT {currentSkill}");
            switch (currentSkill)
            {
                case PeasantSkillType.MultiShot: ShootMulti(); break;
                case PeasantSkillType.SnipeShot: ShootSnipe(); break;
            }
            skillActive = false;
        }
        else
        {
            Debug.Log("[Skill] SHOOT Basic");
            ShootBasic();
        }
    }

    public string[] GetSkillNames() => new[] { "다발 화살", "저격 화살" };

    private void ShootBasic()
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v = new Vector2(dir * shootForce, upwardBias);
        SpawnArrow(v, ArrowType.Normal);
    }

    private void ShootMulti()
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 baseV = new Vector2(dir * shootForce, upwardBias);
        float spreadDeg = 15f;
        for (int i = -1; i <= 1; i++)
        {
            var v = (Vector2)(Quaternion.AngleAxis(i * spreadDeg, Vector3.forward) * baseV);
            SpawnArrow(v, ArrowType.Normal);
        }
    }

    private void ShootSnipe()
    {
        float dir = (transform.localScale.x < 0) ? 1f : -1f;
        Vector2 v0 = new Vector2(dir * shootForce * 1.6f, 0f);
        SpawnArrow(v0, ArrowType.Snipe);
    }

    private void SpawnArrow(Vector2 velocity, ArrowType type)
    {
        var go = Instantiate(arrowPrefab, firePoint.position, Quaternion.identity);
        go.transform.SetParent(null, true);

        var proj = go.GetComponent<ArrowProjectile>();
        if (!proj) { Debug.LogWarning("[Skill] ArrowProjectile missing on prefab!"); return; }

        proj.arrowType = type;
        proj.SetLifeTime(arrowLife);
        proj.Launch(velocity, gameObject);
    }
}
