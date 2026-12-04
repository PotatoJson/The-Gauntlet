using UnityEngine;

/// <summary>Earth: a slow, heavy, short-range rock. Less damage, but the hit staggers.</summary>
public class EarthProjectile : BaseSkillProjectile
{
    [Header("Earth")]
    public float StaggerSeconds = 1.2f;
    private const float BossStaggerScale = 0.3f;

    protected override bool Strike(BaseEnemy enemy)
    {
        // Stun first: the hit's own hit-stun makes the enemy immune to ApplyStun for a moment.
        enemy.ApplyStun(StaggerSeconds * TierStrength * (IsBoss(enemy) ? BossStaggerScale : 1f));
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        return false;
    }
}
