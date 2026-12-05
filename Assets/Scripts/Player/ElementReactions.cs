using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

public enum ElementReaction { None, Shatter, Overload, Firestorm, Superconduct, Blizzard, Tempest, Crystallise }

/// <summary>
/// Two gauntlets of different elements react. Every hit from an elemental gauntlet builds its element up on the enemy, until
/// there's enough of both (<see cref="RuleFor"/>). A small enemy reacts there and then; a tougher one's held, primed, until
/// both fists strike it together (the Twin Strike) or a fully drawn arrow does. A heavy counts for two hits, a Swift
/// gauntlet's jab for half of one. What an enemy dies with passes to the nearest. What's been built up shows
/// over the enemy's head (<see cref="ReactionMeter"/>), and drains if it's left alone.
///
/// A reaction's damage comes from the damage that built it up, so it's worth as much to a slow, hard hitter as to a quick
/// one, and grows with the player's own.
///
/// A gauntlet has no element until an infusion gem on its wrist gives it one (<see cref="StatGemData.Infusion"/>). With
/// none, a Swift gauntlet's jabs are a catalyst instead: each primes the enemy, and the other gauntlet's next elemental hit
/// spends it, on a stronger reaction if it sets one off, or on a harder hit.
///
/// Works from the gauntlets' elements alone; Physical (the plain gauntlet) never builds up. The Attunement gem (the
/// passive skill gem) is what makes reactions strong: each gauntlet of the pair with it adds to them, more at higher gem
/// tiers (see <see cref="Power"/>).
///
///   Fire + Ice        Shatter       a big burst on the target
///   Fire + Lightning  Overload      an explosion that hits everything around it
///   Fire + Wind       Firestorm     sets everything around it burning
///   Ice + Lightning   Superconduct  locks the target up
///   Ice + Wind        Blizzard      frost on everything around it
///   Lightning + Wind  Tempest       lightning leaps to five enemies
///   Earth + any       Crystallise   a burst, and a crystal shield that takes the player's next hit
/// </summary>
public static class ElementReactions
{
    // Building up, in hits
    private const float HeavyHits = 2f, JabHits = 0.5f;
    public const float CooldownSeconds = 1f;           // after a reaction, before it starts again
    private const float PassRadius = 5f;               // what a dying enemy has goes this far

    /// <summary>What it takes: hits in all, at least this many of each element; and whether it goes off by itself.</summary>
    public struct Rule
    {
        public int Total, Each;
        public bool Auto;
        /// <summary>The most one element can be of it.</summary>
        public int Most => Total - Each;
    }

    // Strength: what there is with no Attunement; each attuned gauntlet adds this x its gem tier's multiplier (1 / 1.5 / 2).
    public const float BasePower = 0.6f, MaxPower = 2f;
    public const float PowerPerAttunement = 0.4f;
    private const float MinTimeScale = 0.5f, MaxTimeScale = 1.5f; // lock-up and shield last this much less / more at most

    // Sizes, as shares of the damage that built it up (both elements').
    private const float ShatterDamage = 0.4f;
    private const float OverloadDamage = 0.25f, OverloadRadius = 4f;
    private const float FirestormBurnPerSecond = 0.07f, FirestormSeconds = 4f, FirestormRadius = 5f;
    private const float SuperconductDamage = 0.2f, SuperconductSeconds = 1.8f, SuperconductBossSeconds = 0.8f;
    private const float BlizzardDamage = 0.12f, BlizzardRadius = 5f;
    private const int BlizzardStacks = 4;
    private const float TempestDamage = 0.18f, TempestRadius = 8f;
    private const int TempestJumps = 5;
    private const float CrystalliseDamage = 0.2f, CrystalShieldSeconds = 6f;

    // A Swift gauntlet's jabs, with no element of their own
    public const int MaxCatalyst = 5;
    private const float JabSeconds = 4f;               // what they've built up is gone this long after the last one
    private const float CatalystPerJab = 0.1f;         // onto the reaction, up to +50%...
    private const float CatalystHitPerJab = 0.2f;      // ...or onto the hit, where there's none to be had, up to double
    private static readonly Color CatalystColour = new Color(0.85f, 0.6f, 1f);

    public static readonly Color FireColour = new Color(1f, 0.45f, 0.12f);
    public static readonly Color IceColour = new Color(0.45f, 0.8f, 1f);
    public static readonly Color LightningColour = new Color(1f, 0.92f, 0.3f);
    public static readonly Color WindColour = new Color(0.6f, 1f, 0.85f);
    public static readonly Color EarthColour = new Color(0.75f, 0.55f, 0.3f);

    /// <summary>What these two elements make together (order doesn't matter). None for the same element or Physical.</summary>
    public static ElementReaction Between(ElementType a, ElementType b)
    {
        if (a == b || a == ElementType.Physical || b == ElementType.Physical) return ElementReaction.None;
        if (a == ElementType.Earth || b == ElementType.Earth) return ElementReaction.Crystallise;

        bool Pair(ElementType x, ElementType y) => (a == x && b == y) || (a == y && b == x);
        if (Pair(ElementType.Fire, ElementType.Ice)) return ElementReaction.Shatter;
        if (Pair(ElementType.Fire, ElementType.Lightning)) return ElementReaction.Overload;
        if (Pair(ElementType.Fire, ElementType.Wind)) return ElementReaction.Firestorm;
        if (Pair(ElementType.Ice, ElementType.Lightning)) return ElementReaction.Superconduct;
        if (Pair(ElementType.Ice, ElementType.Wind)) return ElementReaction.Blizzard;
        if (Pair(ElementType.Lightning, ElementType.Wind)) return ElementReaction.Tempest;
        return ElementReaction.None;
    }

    /// <summary>A small enemy takes three hits, however they're shared; a tougher one three of each, a boss five.</summary>
    public static Rule RuleFor(BaseEnemy enemy)
    {
        if (enemy is DemonBoss || enemy is HellLord || enemy is InkShadow) return new Rule { Total = 10, Each = 5 };
        if (enemy is EliteEnemy || enemy is ShieldEnemy || enemy is CasterEnemy) return new Rule { Total = 6, Each = 3 };
        return new Rule { Total = 3, Each = 1, Auto = true };
    }

    /// <summary>
    /// How strong a reaction is, from the Attunement on each of the two gauntlets: 0.6 with none, +0.4 / 0.6 / 0.8 for
    /// each attuned gauntlet by its gem tier (I / II / III), and never more than 2. One attuned tier I gauntlet = 1.
    /// </summary>
    public static float Power(AttackPassive first, AttackPassive second)
    {
        return Mathf.Min(MaxPower, BasePower + Share(first) + Share(second));
    }

    // Attunement's half and more; an infusion gem, which is already the element itself, only what its tier adds.
    private static float Share(AttackPassive gem) =>
        (gem.Active ? PowerPerAttunement * gem.Strength : 0f)
        + (gem.Infusion > 0 ? PowerPerAttunement * (GemTierInfo.SkillDamageMultiplier(gem.Infusion) - 1f) : 0f);

    // Building up, in hits: a skill's own hit, and what it splashes or ticks.
    public const float SkillHits = 2f, SkillSplashHits = 1f;

    /// <summary>A punch (or an arrow) landed: builds its element up on the enemy, and sets off the reaction when both are there.</summary>
    /// <param name="attunement">The punching gauntlet's Attunement (its passive skill gem), if any.</param>
    /// <param name="detonates">Sets off what's primed, as both fists of a Twin Strike do.</param>
    public static void OnPunch(HitboxController fist, ElementType element, AttackPassive attunement, BaseEnemy enemy, int damage, bool heavy, bool detonates = false)
    {
        if (element != ElementType.Physical)
        {
            OnHit(fist, element, attunement, enemy, damage, attunement.Twin ? 1f : heavy ? HeavyHits : attunement.Jab ? JabHits : 1f, detonates || attunement.Twin);
            return;
        }

        // A bare Swift gauntlet's jab: primes them for the other hand.
        if (enemy == null || fist == null || !attunement.Jab || enemy.IsDead()) return;
        ElementMark mark = ElementMark.For(enemy);
        mark.LastJab = Time.time;
        mark.CatalystFist = fist;
        mark.Catalyst = Mathf.Min(MaxCatalyst, mark.Catalyst + 1);
        HellFx.ElementHit(enemy.transform.position + Vector3.up, 0.5f + 0.2f * mark.Catalyst, CatalystColour);
    }

    /// <summary>Anything of an element landed (a punch, an arrow, a skill), from the gauntlet on <paramref name="fist"/>:
    /// builds it up by this many hits' worth.</summary>
    public static void OnHit(HitboxController fist, ElementType element, AttackPassive attunement, BaseEnemy enemy, float damage, float hits, bool detonates = false)
    {
        if (enemy == null || fist == null || element == ElementType.Physical) return;

        ElementMark mark = ElementMark.For(enemy);
        Vector3 at = enemy.transform.position + Vector3.up;

        // What the other hand's bare jabs have built up, spent on this.
        if (Time.time - mark.LastJab > JabSeconds) mark.Catalyst = 0;
        int catalyst = mark.CatalystFist != fist ? mark.Catalyst : 0;
        if (catalyst > 0) mark.Catalyst = 0;

        PlayerCombat combat = fist.GetComponentInParent<PlayerCombat>();
        bool right = combat != null && fist == combat.RightFist;
        ElementType other = OtherHand(combat, right);
        ElementReaction reaction = Between(element, other);
        if (reaction != ElementReaction.None && Time.time >= mark.CooldownUntil)
        {
            HellFx.ElementHit(at, 0.4f + 0.3f * hits, PlayerBow.Colour(element));
            bool passed = mark.Passed;
            if (mark.Build(right, element, other, hits, damage, attunement, detonates, out float built, out AttackPassive otherGem))
            {
                if (attunement.Twin) SteamAchievements.Unlock(SteamAchievements.TwinStrike);
                if (passed) SteamAchievements.Unlock(SteamAchievements.ChainReaction);
                mark.CooldownUntil = Time.time + CooldownSeconds;
                Trigger(reaction, enemy, Mathf.Max(5f, built), Power(otherGem, attunement) * (1f + CatalystPerJab * catalyst), fist,
                    other == ElementType.Earth ? element : other, element);
                return;
            }
            if (mark.Primed && !enemy.IsDead()) combat.TeachTwin();
        }
        if (catalyst == 0 || enemy.IsDead()) return;
        HellFx.ElementHit(at, 0.8f + 0.25f * catalyst, PlayerBow.Colour(element));
        Hurt(enemy, damage * CatalystHitPerJab * catalyst);
    }

    /// <summary>An enemy dies with some built up: it goes to the nearest, who hasn't long to wait for it.</summary>
    public static void PassOn(ElementMark from, BaseEnemy dead)
    {
        BaseEnemy nearest = null;
        float best = PassRadius;
        foreach (BaseEnemy enemy in Around(dead.transform.position, PassRadius))
        {
            float away = Vector3.Distance(enemy.transform.position, dead.transform.position);
            if (enemy == dead || away >= best) continue;
            best = away;
            nearest = enemy;
        }
        if (nearest != null) PassedOn.Send(from, dead.transform.position + Vector3.up, nearest);
    }

    private static ElementType OtherHand(PlayerCombat combat, bool right)
    {
        PlayerStatsManager stats = combat != null ? combat.GetComponent<PlayerStatsManager>() : null;
        if (stats == null) return ElementType.Physical;
        RunTimeGauntlet gauntlet = right ? stats.SecondaryGauntlet : stats.PrimaryGauntlet;
        return gauntlet != null ? gauntlet.Element : ElementType.Physical;
    }

    private static void Trigger(ElementReaction reaction, BaseEnemy target, float built, float power, MonoBehaviour runner, ElementType first, ElementType second)
    {
        Vector3 at = target.transform.position + Vector3.up;
        Color colour = ColourOf(reaction, first, second);
        // Bigger word for a stronger reaction: half strength is small, fully attuned at tier III is large.
        ReactionPopup.Show(at + Vector3.up * 1.4f, Name(reaction), colour, Mathf.Lerp(0.75f, 1.4f, Mathf.InverseLerp(BasePower, MaxPower, power)));

        float hit = built * power; // every damage and burn below scales with the strength
        Seen(reaction);
        float timeScale = Mathf.Clamp(power, MinTimeScale, MaxTimeScale);
        ReactionVfx fx = ReactionVfx.Instance;
        Vector3 feet = target.transform.position;
        float lockSeconds = (target is DemonBoss || target is HellLord || target is InkShadow ? SuperconductBossSeconds : SuperconductSeconds) * timeScale;

        switch (reaction)
        {
            case ElementReaction.Shatter:
                Hurt(target, hit * ShatterDamage);
                EnemyFx.Impact(feet, 2.4f, colour);
                if (fx != null)
                {
                    ReactionVfx.Play(fx.shatterBurst, at, 2.2f);
                    ReactionVfx.Play(fx.shatterCross, at, 1.6f);
                }
                Sound("event:/Boss/Glass_Shatter", at);
                Kick(0.12f);
                break;

            case ElementReaction.Overload:
                foreach (BaseEnemy enemy in Around(feet, OverloadRadius)) Hurt(enemy, hit * OverloadDamage);
                EnemyFx.Impact(feet, OverloadRadius, colour);
                if (fx != null)
                {
                    ReactionVfx.Play(fx.overloadExplosion, at, 2.6f);
                    ReactionVfx.Play(fx.electricHit, at, 2f);
                }
                Sound("event:/Enemies/Fireball_Explode", at);
                Kick(0.18f);
                break;

            case ElementReaction.Firestorm:
                foreach (BaseEnemy enemy in Around(feet, FirestormRadius))
                {
                    StatusManager.For(enemy).ApplyStatus(new BurnStatus(Mathf.Max(1f, hit * FirestormBurnPerSecond), FirestormSeconds));
                    if (fx != null) ReactionVfx.Play(fx.fireHit, enemy.transform.position + Vector3.up, 1.3f);
                }
                EnemyFx.Impact(feet, FirestormRadius, colour);
                if (fx != null) ReactionVfx.Play(fx.fireSpiral, feet + Vector3.up * 0.3f, FirestormRadius * 0.42f);
                Sound("event:/Skills/Skill_Fire", at);
                break;

            case ElementReaction.Superconduct:
                Hurt(target, hit * SuperconductDamage);
                if (!target.IsDead())
                {
                    runner.StartCoroutine(Paralyse(target, lockSeconds));
                    if (fx != null) ReactionVfx.Play(fx.electrified, at, 1.6f, target.transform, lockSeconds);
                }
                EnemyFx.Strike(at, 1.6f, colour);
                if (fx != null) ReactionVfx.Play(fx.iceHit, at, 1.8f);
                Sound("event:/Enemies/Eye_Zap", at);
                Kick(0.08f);
                break;

            case ElementReaction.Blizzard:
                foreach (BaseEnemy enemy in Around(feet, BlizzardRadius))
                {
                    Hurt(enemy, hit * BlizzardDamage);
                    if (fx != null) ReactionVfx.Play(fx.iceHit, enemy.transform.position + Vector3.up, 1.3f);
                    if (enemy.IsDead()) continue;
                    StatusManager status = StatusManager.For(enemy);
                    FrostStatus frost = status.Get<FrostStatus>();
                    if (frost == null) { frost = new FrostStatus(1f); status.ApplyStatus(frost); }
                    frost.AddStacks(enemy, Mathf.Max(1, Mathf.RoundToInt(BlizzardStacks * power)));
                }
                EnemyFx.Impact(feet, BlizzardRadius, colour);
                if (fx != null) ReactionVfx.Play(fx.iceSpiral, feet + Vector3.up * 0.3f, BlizzardRadius * 0.42f);
                Sound("event:/Skills/Skill_Ice", at);
                break;

            case ElementReaction.Tempest:
                Hurt(target, hit * TempestDamage);
                AttackPassiveEffects.Chain(runner, target, hit * TempestDamage, TempestJumps, TempestRadius,
                    jumped => { if (fx != null) ReactionVfx.Play(fx.electricHit, jumped.transform.position + Vector3.up, 1.4f); });
                EnemyFx.Strike(at, 1.8f, colour);
                if (fx != null)
                {
                    ReactionVfx.Play(fx.electricHit, at, 1.8f);
                    ReactionVfx.Play(fx.windTrails, feet + Vector3.up * 0.5f, 1.5f, null, 1.2f);
                }
                Sound("event:/Enemies/Eye_Zap", at);
                break;

            case ElementReaction.Crystallise:
                Hurt(target, hit * CrystalliseDamage);
                EnemyFx.GroundCrack(feet, 2f, colour);
                if (fx != null) ReactionVfx.Play(fx.groundHit, feet, 1.8f);
                Sound("event:/Boss/Glass_Shatter", at);
                Kick(0.08f);
                PlayerHealth player = Object.FindFirstObjectByType<PlayerHealth>();
                if (player != null) player.GrantCrystalShield(CrystalShieldSeconds * timeScale, colour);
                break;
        }
    }

    // Each reaction, the first time it's ever set off; all seven is an achievement.
    private static void Seen(ElementReaction reaction)
    {
        string flag = "Reaction_" + reaction;
        if (MetaProgress.Flag(flag)) return;
        MetaProgress.SetFlag(flag);
        foreach (ElementReaction each in System.Enum.GetValues(typeof(ElementReaction)))
            if (each != ElementReaction.None && !MetaProgress.Flag("Reaction_" + each)) return;
        SteamAchievements.Unlock(SteamAchievements.Elementalist);
    }

    private static void Kick(float amount)
    {
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(Vector3.up, amount);
    }

    // Reaction damage is quiet: the punch already played the hit feedback.
    private static void Hurt(BaseEnemy enemy, float damage)
    {
        if (enemy == null || enemy.IsDead()) return;
        HitFeel.InMelee = true;
        try { enemy.TakeDamage(Mathf.Max(1f, damage)); }
        finally { HitFeel.InMelee = false; }
        HitFeel.EnemyHit(enemy, enemy.IsDead() ? HitStrength.Kill : HitStrength.Light); // (the punched one's own reaction is the punch's: one hit, one reaction)
    }

    // Locked up: the same freeze the Frost status uses (it stacks safely with hit-stops and other freezes).
    private static System.Collections.IEnumerator Paralyse(BaseEnemy target, float seconds)
    {
        target.FreezeForHitstop();
        yield return new WaitForSeconds(seconds);
        if (target != null) target.UnfreezeFromHitstop();
    }

    private static List<BaseEnemy> Around(Vector3 centre, float radius)
    {
        var found = new List<BaseEnemy>();
        foreach (Collider col in Physics.OverlapSphere(centre, radius))
        {
            BaseEnemy enemy = col.GetComponentInParent<BaseEnemy>();
            if (enemy != null && !enemy.IsDead() && !found.Contains(enemy)) found.Add(enemy);
        }
        return found;
    }

    private static void Sound(string path, Vector3 at) => FMODUnity.RuntimeManager.PlayOneShot(path, at);

    public static string Name(ElementReaction reaction) =>
        new LocalizedString("UIStrings", "React_" + reaction).GetLocalizedString();

    public static Color ColourOf(ElementReaction reaction, ElementType first, ElementType second) => reaction switch
    {
        ElementReaction.Shatter => IceColour,
        ElementReaction.Overload => Color.Lerp(FireColour, LightningColour, 0.5f),
        ElementReaction.Firestorm => FireColour,
        ElementReaction.Superconduct => Color.Lerp(IceColour, LightningColour, 0.4f),
        ElementReaction.Blizzard => Color.Lerp(IceColour, WindColour, 0.4f),
        ElementReaction.Tempest => LightningColour,
        ElementReaction.Crystallise => EarthColour,
        _ => Color.white,
    };
}

/// <summary>What's been built up on an enemy of the player's two elements (see <see cref="ElementReactions"/>).</summary>
public class ElementMark : MonoBehaviour
{
    private const float KeepSeconds = 6f, KeepPrimedSeconds = 14f; // left alone this long (primed, this long)...
    private const float DrainPerSecond = 0.8f; // ...it drains, this many hits a second

    public class Meter
    {
        public ElementType Element;
        public float Hits;     // so far
        public float Damage;   // that they did
        public float LastHit;
        public AttackPassive Gem;
        public bool Right;     // whose hand's it is
    }

    /// <summary>The two being built up (or none), in the order they were met.</summary>
    public readonly List<Meter> Meters = new List<Meter>();
    public ElementReactions.Rule Rule { get; private set; }
    /// <summary>Some of what's built up came from an enemy that died with it.</summary>
    public bool Passed;
    public float CooldownUntil;
    private BaseEnemy _enemy;
    private bool _passed;

    // A bare Swift gauntlet's jabs: how primed they've left it.
    public int Catalyst;
    public HitboxController CatalystFist;
    public float LastJab;

    private readonly Dictionary<ElementType, float> _counts = new Dictionary<ElementType, float>();

    /// <summary>Counts hits of an element (or halves of one) on this enemy: true each time there've been enough.</summary>
    public bool Counts(ElementType element, float hits, float enough)
    {
        _counts.TryGetValue(element, out float so);
        so += hits;
        bool there = so >= enough - 0.001f;
        _counts[element] = there ? so - enough : so;
        return there;
    }

    /// <summary>Goes up by one at each reaction.</summary>
    public int Reactions { get; private set; }

    public static ElementMark For(BaseEnemy enemy)
    {
        ElementMark mark = enemy.GetComponent<ElementMark>();
        if (mark != null) return mark;
        mark = enemy.gameObject.AddComponent<ElementMark>();
        mark._enemy = enemy;
        mark.Rule = ElementReactions.RuleFor(enemy);
        ReactionMeter.Show(enemy, mark);
        return mark;
    }

    /// <summary>All there, of both.</summary>
    public bool Primed => Meters.Count == 2 && Meters[0].Hits > Rule.Each - 0.01f && Meters[1].Hits > Rule.Each - 0.01f
                          && Meters[0].Hits + Meters[1].Hits > Rule.Total - 0.01f;

    /// <summary>Adds to one element. True if it's all there and goes off: both are spent.</summary>
    public bool Build(bool right, ElementType element, ElementType other, float hits, float damage, AttackPassive gem, bool detonates,
        out float built, out AttackPassive otherGem)
    {
        Meters.RemoveAll(m => m.Element != element && m.Element != other); // another gauntlet's, from before
        Meter mine = Of(element), theirs = Of(other);
        mine.Right = right;
        theirs.Right = !right;

        Add(mine, theirs, hits, damage);
        mine.LastHit = Time.time;
        mine.Gem = gem;

        built = 0f;
        otherGem = theirs.Gem;
        if (!Primed || !(Rule.Auto || detonates)) return false;
        built = mine.Damage + theirs.Damage;
        Meters.Clear();
        Passed = false;
        Reactions++;
        return true;
    }

    private void Add(Meter to, Meter other, float hits, float damage)
    {
        float room = Mathf.Min(Rule.Most - to.Hits, Rule.Total - to.Hits - other.Hits);
        if (room <= 0f || hits <= 0f) return;
        to.Damage += damage * Mathf.Min(1f, room / hits); // only what went into it
        to.Hits += Mathf.Min(room, hits);
    }

    /// <summary>Takes on what another enemy died with, if it's of the same two elements (or this has none yet).</summary>
    public void TakeOn(List<Meter> passed)
    {
        if (passed.Count != 2 || Meters.Exists(m => !passed.Exists(p => p.Element == m.Element))) return;
        Passed = true;
        foreach (Meter from in passed)
        {
            Meter mine = Of(from.Element), other = Of(passed.Find(p => p != from).Element);
            mine.Right = from.Right;
            other.Right = !from.Right;
            Add(mine, other, from.Hits, from.Damage);
            mine.LastHit = Time.time;
            mine.Gem = from.Gem;
        }
    }

    private Meter Of(ElementType element)
    {
        Meter meter = Meters.Find(m => m.Element == element);
        if (meter == null) Meters.Add(meter = new Meter { Element = element });
        return meter;
    }

    private void Update()
    {
        if (_enemy != null && _enemy.IsDead())
        {
            if (_passed) return;
            _passed = true;
            if (Meters.Exists(m => m.Hits > 0f)) ElementReactions.PassOn(this, _enemy);
            return;
        }

        bool any = false;
        float keep = Primed ? KeepPrimedSeconds : KeepSeconds;
        foreach (Meter meter in Meters)
        {
            if (meter.Hits > 0f && Time.time - meter.LastHit > keep)
            {
                float left = Mathf.Max(0f, meter.Hits - DrainPerSecond * Time.deltaTime);
                meter.Damage *= left / meter.Hits;
                meter.Hits = left;
            }
            any |= meter.Hits > 0f;
        }
        if (!any) Meters.Clear();
        if (Catalyst > 0 && Time.time - LastJab > 4f) Catalyst = 0;
    }
}

/// <summary>What an enemy died with, on its way to the next: a streak of each element.</summary>
public class PassedOn : MonoBehaviour
{
    private const float Seconds = 0.4f;

    private readonly List<ElementMark.Meter> _meters = new List<ElementMark.Meter>();
    private readonly List<Transform> _streaks = new List<Transform>();
    private Vector3 _from;
    private BaseEnemy _to;
    private float _t;

    public static void Send(ElementMark mark, Vector3 from, BaseEnemy to)
    {
        var passed = new GameObject("PassedOn").AddComponent<PassedOn>();
        passed._meters.AddRange(mark.Meters);
        passed._from = from;
        passed._to = to;
        foreach (ElementMark.Meter meter in mark.Meters)
        {
            if (meter.Hits <= 0f) continue;
            Transform streak = new GameObject("Streak").transform;
            streak.SetParent(passed.transform, false);
            streak.position = from;
            HellFx.Trail(streak, from, 0.3f, 0.25f, Hue.From(PlayerBow.Colour(meter.Element))).emitting = true;
            passed._streaks.Add(streak);
        }
    }

    private void Update()
    {
        _t += Time.deltaTime;
        float u = Mathf.Clamp01(_t / Seconds);
        if (_to == null || _to.IsDead()) { Destroy(gameObject, 0.3f); enabled = false; return; }

        Vector3 end = _to.transform.position + Vector3.up;
        Vector3 side = Vector3.Cross(Vector3.up, end - _from).normalized;
        for (int i = 0; i < _streaks.Count; i++)
        {
            float swing = (_streaks.Count == 1 ? 0f : i == 0 ? 1f : -1f) * Mathf.Sin(u * Mathf.PI) * 0.7f;
            _streaks[i].position = Vector3.Lerp(_from, end, u * u) + side * swing + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.8f;
        }
        if (u < 1f) return;
        ElementMark.For(_to).TakeOn(_meters);
        foreach (ElementMark.Meter meter in _meters) if (meter.Hits > 0f) HellFx.ElementHit(end, 0.9f, PlayerBow.Colour(meter.Element));
        enabled = false;
        Destroy(gameObject, 0.3f);
    }
}
