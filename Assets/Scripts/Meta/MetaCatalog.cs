using UnityEngine;

/// <summary>
/// What the hub sells. The Scribe's Codex pages are permanent upgrades bought with Soul Ink, rank by rank. The Binder's
/// accessories take the luck out of a run: one is worn per run, and it ranks up (I, II, III) from rooms cleared while
/// worn, the way a keepsake does. Names and descriptions are in the "Meta" string table ("Meta_<id>_Name"/"_Desc");
/// icons are Resources/Meta/Icons/<icon>.
/// </summary>
public static class MetaCatalog
{
    public enum PageEffect { MaxHealth, Damage, Stamina, Mana, Potions, InkGain, Fortune, Revive, GemPouch, Regen }

    public class Page
    {
        public string Id;
        public PageEffect Effect;
        public float PerRank;     // how much each rank adds (its unit depends on the effect)
        public int[] Costs;       // one per rank
        public int MaxRank => Costs.Length;
        public int Cost(int currentRank) => currentRank < Costs.Length ? Costs[currentRank] : 0;
    }

    public static readonly Page[] Pages =
    {
        new Page { Id = "vitality",  Effect = PageEffect.MaxHealth, PerRank = 15f,  Costs = new[] { 40, 70, 110, 160, 220 } },
        new Page { Id = "mending",   Effect = PageEffect.Regen,     PerRank = 1f,   Costs = new[] { 60, 130, 220 } }, // health back out of combat: none without it
        new Page { Id = "ferocity",  Effect = PageEffect.Damage,    PerRank = 0.06f, Costs = new[] { 50, 90, 140, 200, 270 } },
        new Page { Id = "endurance", Effect = PageEffect.Stamina,   PerRank = 15f,  Costs = new[] { 40, 80, 130 } },
        new Page { Id = "wellspring",Effect = PageEffect.Mana,      PerRank = 15f,  Costs = new[] { 40, 80, 130 } },
        new Page { Id = "satchel",   Effect = PageEffect.Potions,   PerRank = 1f,   Costs = new[] { 120, 260 } },
        new Page { Id = "inkwell",   Effect = PageEffect.InkGain,   PerRank = 0.15f, Costs = new[] { 60, 120, 200 } },
        new Page { Id = "fortune",   Effect = PageEffect.Fortune,   PerRank = 0.12f, Costs = new[] { 80, 150, 240 } },
        new Page { Id = "epilogue",  Effect = PageEffect.Revive,    PerRank = 1f,   Costs = new[] { 250, 500 } },
        new Page { Id = "pouch",     Effect = PageEffect.GemPouch,  PerRank = 1f,   Costs = new[] { 350, 700 } },
    };

    /// <summary>The total a page gives at its current rank (0 if not inscribed).</summary>
    public static float Amount(PageEffect effect)
    {
        foreach (Page p in Pages) if (p.Effect == effect) return p.PerRank * MetaProgress.Rank(p.Id);
        return 0f;
    }

    // ---------------- Accessories
    public enum AccessoryEffect { SkillGem, Element, Gamble, MoreStatGems, StartingObols }

    public class Accessory
    {
        public string Id;
        public string Icon;
        public AccessoryEffect Effect;
        public string Target;      // the skill gem asset name, or the element
        public int Price;
        public Color Tint;         // its colour on the shelf and in the UI
    }

    public static readonly Accessory[] Accessories =
    {
        new Accessory { Id = "quill",    Icon = "acc_quill",  Effect = AccessoryEffect.SkillGem, Target = "SpiritBow",  Price = 120, Tint = new Color(0.55f, 0.85f, 1f) },
        new Accessory { Id = "seal",     Icon = "acc_seal",   Effect = AccessoryEffect.SkillGem, Target = "Projectile", Price = 120, Tint = new Color(1f, 0.55f, 0.25f) },
        new Accessory { Id = "locket",   Icon = "acc_locket", Effect = AccessoryEffect.SkillGem, Target = "Attunement", Price = 120, Tint = new Color(0.8f, 0.6f, 1f) },
        new Accessory { Id = "sigil_fire",      Icon = "acc_sigil_fire",      Effect = AccessoryEffect.Element, Target = "Fire",      Price = 90, Tint = new Color(1f, 0.4f, 0.2f) },
        new Accessory { Id = "sigil_ice",       Icon = "acc_sigil_ice",       Effect = AccessoryEffect.Element, Target = "Ice",       Price = 90, Tint = new Color(0.45f, 0.85f, 1f) },
        new Accessory { Id = "sigil_lightning", Icon = "acc_sigil_lightning", Effect = AccessoryEffect.Element, Target = "Lightning", Price = 90, Tint = new Color(1f, 0.9f, 0.3f) },
        new Accessory { Id = "sigil_wind",      Icon = "acc_sigil_wind",      Effect = AccessoryEffect.Element, Target = "Wind",      Price = 90, Tint = new Color(0.55f, 1f, 0.6f) },
        new Accessory { Id = "sigil_earth",     Icon = "acc_sigil_earth",     Effect = AccessoryEffect.Element, Target = "Earth",     Price = 90, Tint = new Color(0.8f, 0.6f, 0.35f) },
        new Accessory { Id = "die",      Icon = "acc_die",      Effect = AccessoryEffect.Gamble,       Price = 150, Tint = new Color(1f, 0.85f, 0.5f) },
        new Accessory { Id = "bookmark", Icon = "acc_bookmark", Effect = AccessoryEffect.MoreStatGems, Price = 180, Tint = new Color(1f, 0.75f, 0.3f) },
        new Accessory { Id = "purse",    Icon = "acc_purse",    Effect = AccessoryEffect.StartingObols, Price = 110, Tint = new Color(1f, 0.82f, 0.4f) },
    };

    public static Accessory FindAccessory(string id)
    {
        foreach (Accessory a in Accessories) if (a.Id == id) return a;
        return null;
    }

    public static Accessory Worn => FindAccessory(MetaProgress.Equipped);

    /// <summary>Rooms cleared while worn to reach rank II and III.</summary>
    public static readonly int[] RankXp = { 0, 8, 20 };
    public const int MaxAccessoryRank = 3;

    public static int RankForXp(int xp)
    {
        int rank = 1;
        for (int i = 1; i < RankXp.Length; i++) if (xp >= RankXp[i]) rank = i + 1;
        return rank;
    }


    // ---------------- The Compendium's bestiary: every foe, by its script (what a kill or a first sighting records)
    public static readonly (string Id, bool Boss)[] Foes =
    {
        ("BasicEnemy", false), ("EliteEnemy", false), ("EyeEnemy", false), ("CasterEnemy", false), ("ShieldEnemy", false),
        ("SpinningEnemy", false), ("BiterEnemy", false), ("ArcherEnemy", false), ("PriestEnemy", false), ("SummonerEnemy", false),
        ("DemonBoss", true), ("HellLord", true), ("InkShadow", true),
    };

    public static Sprite Icon(string icon) => MetaUi.Sprite(icon);
}
