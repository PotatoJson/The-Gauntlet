using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the gauntlet that threw a punch adds to it: the passive skill gem socketed in that gauntlet,
/// resolved against the gauntlet's element. Default (Active = false) is a plain punch.
/// </summary>
public struct AttackPassive
{
    public bool Active;
    public int Infusion;  // the tier of the infusion gem its element comes from, or 0 (see ElementReactions)
    public bool Jab;      // thrown by a Swift gauntlet: too quick to leave an element every time
    public GauntletStyle Style; // of the gauntlet that threw it (HitboxController: Conduit's mana, Bloodbound's healing)
    public bool Twin;     // one fist of a Twin Strike, which sets off what's been built up (ElementReactions)
    public bool Resonant; // both hands are of its element: they can't react, so each does a little more (AttackPassiveEffects)
    public ElementType Element;
    public int Tier;

    /// <summary>An element with no Attunement to bring it out: only a little of it shows.</summary>
    public bool Faint => !Active && Element != ElementType.Physical;

    /// <summary>Higher tiers push the elemental effects harder (same curve as skill damage).</summary>
    public float Strength => GemTierInfo.SkillDamageMultiplier(Tier);
}

/// <summary>On-hit effects of the passive skill gem, by element. Earth and Wind change how the swing itself
/// behaves and live in PlayerCombat / PlayerHealth instead.</summary>
public static class AttackPassiveEffects
{
    // Fire: basic attacks set the enemy alight.
    private const float BurnDamageFraction = 0.3f; // of the hit, every second
    private const float BurnSeconds = 4f;

    // Lightning: the hit arcs on to the nearest enemies.
    private const int LightJumps = 2;
    private const float LightRadius = 6f;
    private const float LightDamageFraction = 0.4f;
    private const int HeavyJumps = 3;
    private const float HeavyRadius = 9f;
    private const float HeavyDamageFraction = 0.6f;
    private const float JumpDelay = 0.08f;

    // Ice: stacks of frost.
    private const int LightStacks = 1;
    private const int HeavyStacks = 2;

    // Without Attunement, a little of the same. A Swift gauntlet's jab counts for half a hit.
    private const float FaintBurnFraction = 0.1f, FaintBurnSeconds = 2f;
    private const float FaintHitsToFrost = 2f;
    private const float FaintJumpFraction = 0.3f;

    // A Swift gauntlet has no heavy, which is where Earth and Lightning-without-Attunement show: its jabs get their own.
    private const float JabsToStagger = 3f, FaintJabsToStagger = 5f; // Earth: the jab that makes it staggers the enemy
    private const float JabStaggerSeconds = 0.7f, FaintJabStaggerSeconds = 0.4f, BossStaggerScale = 0.3f;
    private const float FaintJabsToArc = 3f;                         // Lightning: the jab that makes it arcs once

    // Both hands of one element. Wind's (quicker light punches) and Earth's (a charge that can't be broken) are PlayerCombat's.
    public const int ResonantBurns = 3;      // burns stack this high
    public const int ResonantFreezeAt = 7;   // stacks of frost
    public const int ResonantJumps = 1;      // more

    /// <summary>How high this one's burns stack.</summary>
    public static int BurnStacks(AttackPassive passive) => passive.Resonant ? ResonantBurns : 1;

    /// <summary>How many stacks of its frost freeze.</summary>
    public static int FreezeAt(AttackPassive passive) => passive.Resonant ? ResonantFreezeAt : FrostStatus.StacksToFreeze;

    private static Material _zapMaterial;

    public static void OnHit(AttackPassive passive, BaseEnemy enemy, int damage, CombatInput attack, MonoBehaviour runner)
    {
        if (enemy == null) return;
        if (passive.Faint) { OnFaintHit(passive, enemy, damage, attack, runner); return; }
        if (!passive.Active) return;

        switch (passive.Element)
        {
            case ElementType.Fire:
                if (attack == CombatInput.Light && !enemy.IsDead())
                {
                    float dps = Mathf.Max(1f, damage * BurnDamageFraction * passive.Strength);
                    StatusManager.For(enemy).ApplyStatus(new BurnStatus(dps, BurnSeconds, BurnStacks(passive)));
                }
                break;

            case ElementType.Ice:
                if (!enemy.IsDead())
                {
                    StatusManager status = StatusManager.For(enemy);
                    FrostStatus frost = status.Get<FrostStatus>();
                    if (frost == null)
                    {
                        frost = new FrostStatus(passive.Strength);
                        status.ApplyStatus(frost);
                    }
                    frost.AddStacks(enemy, attack == CombatInput.Heavy ? HeavyStacks : LightStacks, FreezeAt(passive));
                }
                break;

            case ElementType.Lightning:
                bool heavy = attack == CombatInput.Heavy;
                runner.StartCoroutine(ChainRoutine(enemy,
                    damage * (heavy ? HeavyDamageFraction : LightDamageFraction) * passive.Strength,
                    (heavy ? HeavyJumps : LightJumps) + (passive.Resonant ? ResonantJumps : 0),
                    heavy ? HeavyRadius : LightRadius));
                break;

            case ElementType.Earth:
                if (passive.Jab && !enemy.IsDead() && ElementMark.For(enemy).Counts(ElementType.Earth, 1f, JabsToStagger))
                    Stagger(enemy, JabStaggerSeconds * passive.Strength);
                break;
        }
    }

    private static void Stagger(BaseEnemy enemy, float seconds) =>
        enemy.ApplyStun(seconds * (enemy is DemonBoss || enemy is HellLord || enemy is InkShadow ? BossStaggerScale : 1f));

    private static void OnFaintHit(AttackPassive passive, BaseEnemy enemy, int damage, CombatInput attack, MonoBehaviour runner)
    {
        float hits = passive.Jab ? 0.5f : 1f;
        switch (passive.Element)
        {
            case ElementType.Fire:
                if (attack != CombatInput.Light || enemy.IsDead() || !ElementMark.For(enemy).Counts(ElementType.Fire, hits, 1f)) break;
                StatusManager.For(enemy).ApplyStatus(new BurnStatus(Mathf.Max(1f, damage * FaintBurnFraction), FaintBurnSeconds, BurnStacks(passive)));
                break;

            case ElementType.Ice:
                if (enemy.IsDead() || !ElementMark.For(enemy).Counts(ElementType.Ice, hits, FaintHitsToFrost)) break;
                StatusManager status = StatusManager.For(enemy);
                FrostStatus frost = status.Get<FrostStatus>();
                if (frost == null) { frost = new FrostStatus(1f); status.ApplyStatus(frost); }
                frost.AddStacks(enemy, 1, FreezeAt(passive));
                break;

            case ElementType.Lightning:
                if (attack == CombatInput.Heavy || (passive.Jab && ElementMark.For(enemy).Counts(ElementType.Lightning, 1f, FaintJabsToArc)))
                    runner.StartCoroutine(ChainRoutine(enemy, damage * FaintJumpFraction, 1 + (passive.Resonant ? ResonantJumps : 0), LightRadius));
                break;

            case ElementType.Earth:
                if (passive.Jab && !enemy.IsDead() && ElementMark.For(enemy).Counts(ElementType.Earth, 1f, FaintJabsToStagger))
                    Stagger(enemy, FaintJabStaggerSeconds);
                break;
        }
    }

    /// <summary>Lightning leaps on from <paramref name="first"/> to the nearest enemies, one after another.</summary>
    public static void Chain(MonoBehaviour runner, BaseEnemy first, float damage, int jumps, float radius, System.Action<BaseEnemy> onJump = null) =>
        runner.StartCoroutine(ChainRoutine(first, damage, jumps, radius, onJump));

    private static IEnumerator ChainRoutine(BaseEnemy first, float damage, int jumps, float radius, System.Action<BaseEnemy> onJump = null)
    {
        var alreadyHit = new HashSet<BaseEnemy> { first };
        BaseEnemy from = first;

        for (int i = 0; i < jumps; i++)
        {
            yield return new WaitForSeconds(JumpDelay);
            if (from == null) yield break;

            BaseEnemy next = FindNearest(from.transform.position, radius, alreadyHit);
            if (next == null) yield break;

            alreadyHit.Add(next);
            Zap(from.transform.position + Vector3.up, next.transform.position + Vector3.up);
            onJump?.Invoke(next);

            // Quiet damage: the punch itself already played the hit feedback.
            HitFeel.InMelee = true;
            try { next.TakeDamage(Mathf.Max(1f, damage)); }
            finally { HitFeel.InMelee = false; }

            HitFeel.EnemyHit(next, next.IsDead() ? HitStrength.Kill : HitStrength.Light); // each one it leaps to feels it (a kill too)

            from = next;
        }
    }

    private static BaseEnemy FindNearest(Vector3 position, float radius, HashSet<BaseEnemy> exclude)
    {
        BaseEnemy best = null;
        float bestDistance = float.MaxValue;

        foreach (Collider col in Physics.OverlapSphere(position, radius))
        {
            BaseEnemy candidate = col.GetComponentInParent<BaseEnemy>();
            if (candidate == null || candidate.IsDead() || exclude.Contains(candidate)) continue;

            float distance = (candidate.transform.position - position).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }
        return best;
    }

    // A short, jagged yellow line between two enemies.
    private static void Zap(Vector3 from, Vector3 to)
    {
        if (_zapMaterial == null)
        {
            Material flat = Resources.Load<Material>("HitFlashWhite");
            if (flat == null) return;

            _zapMaterial = new Material(flat);
            Color yellow = new Color(1f, 0.93f, 0.35f, 1f);
            _zapMaterial.SetColor("_BaseColor", yellow);
            _zapMaterial.SetColor("_Color", yellow);
        }

        var go = new GameObject("ChainZap");
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = _zapMaterial;
        line.useWorldSpace = true;
        line.numCapVertices = 2;
        line.widthMultiplier = 0.1f;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        const int points = 7;
        line.positionCount = points;
        for (int i = 0; i < points; i++)
        {
            float t = i / (float)(points - 1);
            Vector3 p = Vector3.Lerp(from, to, t);
            if (i > 0 && i < points - 1) p += Random.insideUnitSphere * 0.25f; // jag the inside points only
            line.SetPosition(i, p);
        }

        Object.Destroy(go, 0.12f);
    }
}
