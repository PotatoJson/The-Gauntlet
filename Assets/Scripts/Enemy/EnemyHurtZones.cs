using UnityEngine;

public enum HurtZone { Body, Head, Legs }

/// <summary>
/// Where on an enemy a blow lands: its head, its body or its legs, each a ball on one of its bones (so they go where
/// the animation takes them). Whoever lands the blow asks which is nearest to it; a head shot hurts more and snaps the
/// head back, a leg shot less. Set up on the prefab (Tools > Enemies > Build Hurt Zones puts the usual ones on an
/// enemy built like a man); select the enemy to see them.
/// </summary>
public class EnemyHurtZones : MonoBehaviour
{
    [System.Serializable]
    public struct Zone
    {
        public HurtZone Where;
        public Transform Bone;
        [Tooltip("Metres, in the world (not scaled with the enemy)")]
        public float Radius;
    }

    public Zone[] Zones = new Zone[0];
    [Tooltip("What a blow there does, of its damage")]
    public float HeadDamage = 1.3f, LegDamage = 0.85f;

    /// <summary>The zone whose ball that point is in, or nearest to.</summary>
    public HurtZone At(Vector3 point)
    {
        HurtZone nearest = HurtZone.Body;
        float best = float.MaxValue;
        foreach (Zone zone in Zones)
        {
            if (zone.Bone == null) continue;
            float gap = Vector3.Distance(point, zone.Bone.position) - zone.Radius;
            if (gap < best) { best = gap; nearest = zone.Where; }
        }
        return nearest;
    }

    public float Damage(HurtZone zone) => zone == HurtZone.Head ? HeadDamage : zone == HurtZone.Legs ? LegDamage : 1f;

    /// <summary>The zone a blow at that point on that enemy lands in, and what it does to its damage (the body, and 1,
    /// for an enemy with no zones).</summary>
    public static HurtZone Of(BaseEnemy enemy, Vector3 point, out float damage)
    {
        damage = 1f;
        if (enemy == null || !enemy.TryGetComponent(out EnemyHurtZones zones)) return HurtZone.Body;
        HurtZone zone = zones.At(point);
        damage = zones.Damage(zone);
        return zone;
    }

    private void OnDrawGizmosSelected()
    {
        foreach (Zone zone in Zones)
        {
            if (zone.Bone == null) continue;
            Gizmos.color = zone.Where == HurtZone.Head ? new Color(1f, 0.3f, 0.2f, 0.8f) : zone.Where == HurtZone.Legs ? new Color(0.3f, 0.6f, 1f, 0.8f) : new Color(1f, 0.9f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(zone.Bone.position, zone.Radius);
        }
    }
}
