using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the Attunement gem does in a gauntlet with a style of its own (<see cref="GauntletStyle"/>), which has no element
/// for it to draw on: it bursts with the OTHER gauntlet's. A Guard gauntlet bursts on a parry, a Swift one with the first
/// jab out of a quick step. Fire, Ice and Lightning do to everything caught what their own Attunement does to one enemy;
/// Earth raises the crystal shield; Wind, and no element at all, stagger.
/// </summary>
public static class StyleAttunement
{
    private const float StunSeconds = 0.8f;
    private const float ShieldSeconds = 4f;

    public static void Burst(PlayerHealth player, Vector3 at, float radius, ElementType element, int tier, float damage, MonoBehaviour runner, bool bare = false)
    {
        var passive = new AttackPassive { Active = true, Element = element, Tier = Mathf.Max(1, tier) };
        if (!bare) // bare: the caller shows its own effect, and gives no shield
        {
            HellFx.ElementWave(at, radius, PlayerBow.Colour(element));
            if (element == ElementType.Earth) player.GrantCrystalShield(ShieldSeconds, ElementReactions.EarthColour);
        }

        var caught = new HashSet<BaseEnemy>();
        foreach (Collider hit in Physics.OverlapSphere(at, radius))
        {
            BaseEnemy enemy = hit.GetComponentInParent<BaseEnemy>();
            if (enemy == null || enemy.IsDead() || !caught.Add(enemy)) continue;

            int dealt = Mathf.Max(1, Mathf.RoundToInt(damage * passive.Strength));
            enemy.TakeDamage(dealt);
            HitFeel.EnemyHit(enemy, enemy.IsDead() ? HitStrength.Kill : HitStrength.Heavy);
            if (enemy.IsDead()) continue;
            AttackPassiveEffects.OnHit(passive, enemy, dealt, CombatInput.Light, runner);
            bool boss = enemy is DemonBoss || enemy is HellLord || enemy is InkShadow;
            if (!boss && (element == ElementType.Wind || element == ElementType.Physical)) enemy.ApplyStun(StunSeconds);
        }
    }
}
