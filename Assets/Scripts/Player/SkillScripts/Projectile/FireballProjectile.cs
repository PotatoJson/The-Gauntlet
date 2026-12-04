using System.Collections.Generic;
using UnityEngine;

/// <summary>Fire: the hit burns, and the burst splashes whoever stands close.</summary>
public class FireballProjectile : BaseSkillProjectile
{
    [Header("Fire")]
    public float SplashRadius = 1.5f;
    [Tooltip("Of the hit, to the others in the splash")]
    public float SplashShare = 0.4f;

    [Tooltip("Of the hit, every second, on the enemy it hit: it grows with the player's damage and the gem's tier")]
    public float BurnShare = 0.06f;
    public float BurnDuration = 3f;

    protected override bool Strike(BaseEnemy enemy)
    {
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        if (!enemy.IsDead())
            StatusManager.For(enemy).ApplyStatus(new BurnStatus(Mathf.Max(1f, _calculatedDamage * BurnShare), BurnDuration, AttackPassiveEffects.BurnStacks(Gem)));
        return false;
    }

    protected override void Burst(BaseEnemy struck)
    {
        var splashed = new HashSet<BaseEnemy> { struck };
        foreach (Collider near in Physics.OverlapSphere(transform.position, SplashRadius))
        {
            if (near.TryGetComponent(out BaseEnemy enemy) && splashed.Add(enemy) && !enemy.IsDead())
                Hit(enemy, _calculatedDamage * SplashShare, ElementReactions.SkillSplashHits);
        }
    }
}
