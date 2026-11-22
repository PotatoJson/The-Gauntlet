using UnityEngine;

/// <summary>
/// One-line access to the attack effects the later enemies and the bosses share. The prefabs live in
/// Resources/EnemyFx, so an enemy script needs no references wired up in the inspector.
///
///   Ring    a glowing circle that follows an enemy (a boss's aura, the Beyblade's spin ring)
///   Impact  a flash, shockwave and embers where a heavy hit lands
///   Slash   a crescent swept in front of an enemy for a sword swing
///   Bite    snapping jaws for the Biter
///   FireballCharge  an orb swelling in front of the Eyeball before it shoots
///   Strike  a star of sparks where a punch or blade lands in the air
///   GroundCrack  a patch of cracked floor where a blow hits the ground
///   Fury    flames and embers rising around an enraged enemy
///   BladeTrail  a glowing ribbon behind the tip of a sword
/// Every call quietly does nothing when its prefab is missing, so a combat script never breaks over a visual.
/// </summary>
public static class EnemyFx
{
    public static readonly Color Fire = new Color(1f, 0.45f, 0.12f, 1f);
    public static readonly Color Rage = new Color(1f, 0.2f, 0.1f, 1f);
    public static readonly Color Hell = new Color(0.95f, 0.15f, 0.45f, 1f);

    private static GameObject Load(string name) => Resources.Load<GameObject>("EnemyFx/" + name);

    /// <summary>A circle that follows <paramref name="follow"/> until the enemy dies or <see cref="GroundFx.End"/> is called.</summary>
    public static GroundFx Ring(Transform follow, float radius, Color tint, float lift = 0f, float spinDegrees = 25f)
    {
        GameObject prefab = Load("EnemyGroundFx");
        if (prefab == null || follow == null) return null;

        GroundFx fx = Object.Instantiate(prefab, follow.position, Quaternion.identity).GetComponent<GroundFx>();
        fx.SetSpin(spinDegrees);
        fx.Begin(radius, follow, tint, lift);
        return fx;
    }

    /// <summary>A burst on the floor at (or under) this point.</summary>
    public static void Impact(Vector3 position, float radius, Color tint)
    {
        GameObject prefab = Load("EnemyImpactFx");
        if (prefab == null) return;

        ImpactFx fx = Object.Instantiate(prefab, FloorUnder(position), Quaternion.identity).GetComponent<ImpactFx>();
        fx.Play(radius, tint);
    }

    /// <summary>A crescent swung across the front of <paramref name="owner"/>, sweeping through this many degrees.</summary>
    public static void Slash(Transform owner, float radius, float height, Color tint, float sweepDegrees = 150f, float seconds = 0.28f)
    {
        GameObject prefab = Load("SlashFx");
        if (prefab == null || owner == null) return;

        Vector3 position = owner.position + Vector3.up * height;
        Quaternion facing = Quaternion.Euler(0f, owner.eulerAngles.y, 0f);
        Object.Instantiate(prefab, position, facing).GetComponent<SlashFx>().Play(radius, tint, sweepDegrees, seconds);
    }

    /// <summary>A pair of jaws snapping shut at this point, turned to face the camera.</summary>
    public static void Bite(Vector3 position)
    {
        GameObject prefab = Load("BiteFx");
        if (prefab == null) return;

        Object.Instantiate(prefab, position, Quaternion.identity);
    }

    /// <summary>An orb swelling at this point over <paramref name="seconds"/>; end it with Release or Cancel.</summary>
    public static EyeChargeFx FireballCharge(Vector3 position, float seconds)
    {
        GameObject prefab = Load("EyeChargeFx");
        if (prefab == null) return null;

        EyeChargeFx fx = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<EyeChargeFx>();
        fx.Begin(seconds);
        return fx;
    }

    /// <summary>A star of sparks at this point, turned to face the camera.</summary>
    public static void Strike(Vector3 position, float radius, Color tint)
    {
        GameObject prefab = Load("StrikeFx");
        if (prefab == null) return;

        Camera main = Camera.main;
        Quaternion facing = main != null ? Quaternion.LookRotation(position - main.transform.position) : Quaternion.identity;
        Object.Instantiate(prefab, position, facing).GetComponent<ImpactFx>().Play(radius, tint);
    }

    /// <summary>Cracks the floor at (or under) this point, lying flat on whatever the floor is.</summary>
    public static void GroundCrack(Vector3 position, float radius, Color? glow = null)
    {
        GameObject prefab = Load("GroundCrackFx");
        if (prefab == null) return;

        Vector3 floor = FloorUnder(position, out Vector3 normal);
        Quaternion flat = Quaternion.FromToRotation(Vector3.forward, -normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        Object.Instantiate(prefab, floor, flat).GetComponent<GroundCrackFx>().Play(radius, glow);
    }

    /// <summary>Flames and embers rising around <paramref name="owner"/> until it dies or the effect is stopped.</summary>
    public static ParticleSystem Fury(Transform owner, string prefabName = "FuryFx")
    {
        GameObject prefab = Load(prefabName);
        if (prefab == null || owner == null) return null;

        return Object.Instantiate(prefab, owner).GetComponent<ParticleSystem>();
    }

    /// <summary>A ribbon behind the tip of this sword. It draws only while its <c>emitting</c> is true.</summary>
    public static TrailRenderer BladeTrail(GameObject sword)
    {
        GameObject prefab = Load("BladeTrailFx");
        if (prefab == null || !BladeTip(sword, out Transform blade, out Vector3 tip)) return null;
        return Object.Instantiate(prefab, tip, Quaternion.identity, blade).GetComponent<TrailRenderer>();
    }

    /// <summary>Where a sword's point is (in the world), and the part of it that carries it.</summary>
    public static bool BladeTip(GameObject sword, out Transform blade, out Vector3 tip)
    {
        blade = null;
        tip = Vector3.zero;
        MeshFilter mesh = sword != null ? sword.GetComponentInChildren<MeshFilter>(true) : null;
        if (mesh == null || mesh.sharedMesh == null) return false;

        // The blade runs along the mesh's longest axis, and the grip sits near the origin, so the tip is the far end.
        Bounds bounds = mesh.sharedMesh.bounds;
        Vector3 size = bounds.size;
        int axis = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
        tip = bounds.center;
        tip[axis] += Mathf.Sign(bounds.center[axis]) * bounds.extents[axis];

        blade = mesh.transform;
        tip = blade.TransformPoint(tip);
        return true;
    }

    // The floor below a point; characters standing there don't count as floor.
    private static readonly RaycastHit[] Hits = new RaycastHit[16];

    public static Vector3 FloorUnder(Vector3 point) => FloorUnder(point, out _);

    private static Vector3 FloorUnder(Vector3 point, out Vector3 normal)
    {
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 1.5f, Vector3.down, Hits, 8f, ~0, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        Vector3 floor = point;
        normal = Vector3.up;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = Hits[i];
            if (hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            if (hit.collider.GetComponentInParent<BaseEnemy>() != null) continue;

            if (hit.distance < best)
            {
                best = hit.distance;
                floor = hit.point;
                normal = hit.normal;
            }
        }

        return floor + Vector3.up * 0.05f;
    }
}
