using UnityEngine;

/// <summary>Lightning: the hit jolts, then leaps on to the nearest enemies for less.</summary>
public class LightningProjectile : BaseSkillProjectile
{
    [Header("Lightning")]
    public int Jumps = 2;
    public float JumpRadius = 6f;
    [Tooltip("Of the hit, to each it leaps on to")]
    public float JumpShare = 0.5f;
    public float JoltDuration = 0.3f;

    private const float BossJoltScale = 0.4f;

    protected override bool Strike(BaseEnemy enemy)
    {
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        Jolt(enemy);
        if (Fist != null)
            AttackPassiveEffects.Chain(Fist, enemy, _calculatedDamage * JumpShare,
                Jumps + (Gem.Resonant ? AttackPassiveEffects.ResonantJumps : 0), JumpRadius, Jolt);
        return false;
    }

    private void Jolt(BaseEnemy enemy)
    {
        if (!enemy.IsDead()) StatusManager.For(enemy).ApplyStatus(new JoltedStatus(JoltDuration * (IsBoss(enemy) ? BossJoltScale : 1f)));
    }
}
