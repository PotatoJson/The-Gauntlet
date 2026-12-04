using UnityEngine;

/// <summary>Ice: a slightly slower ball whose hit leaves frost (each stack slows; enough of them freeze).</summary>
public class IceProjectile : BaseSkillProjectile
{
    [Header("Ice")]
    [Tooltip("Frost stacks it leaves: each slows a little, ten freeze (FrostStatus)")]
    public int frostStacks = 3;

    protected override bool Strike(BaseEnemy enemy)
    {
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        if (!enemy.IsDead())
        {
            StatusManager status = StatusManager.For(enemy);
            FrostStatus frost = status.Get<FrostStatus>();
            if (frost == null) { frost = new FrostStatus(TierStrength); status.ApplyStatus(frost); }
            frost.AddStacks(enemy, frostStacks, AttackPassiveEffects.FreezeAt(Gem));
        }
        return false;
    }
}
