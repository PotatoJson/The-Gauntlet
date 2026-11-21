using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the worn accessory does to a run. Each one bends a single roll and leaves the rest of the run to chance, and its
/// rank makes that one result better rather than repeating it:
///  - Quill / Seal / Locket: the first skill gem of the run is theirs, at tier 1 / 2 / 3. Later ones are random.
///  - Sigils: the first gauntlet chest opened offers their element, at least Common / Rare / UltraRare.
///  - Gambler's Die: each cleared room may roll a six, a burst of Soul Ink (the chance and the pot grow with rank).
///  - Bookmark: one more gem on the first stat-gem reward of each level / on every reward / two more on every reward.
///  - Ferryman's Purse: the run starts with 40 / 80 / 130 Obols for the peddler.
/// </summary>
public static class AccessoryEffects
{
    // The worn accessory, if it has this effect, a run is going and its one pick hasn't been made yet.
    private static MetaCatalog.Accessory Ready(MetaCatalog.AccessoryEffect effect)
    {
        RunTracker run = RunTracker.Instance;
        MetaCatalog.Accessory a = MetaCatalog.Worn;
        if (run == null || !run.Active || a == null || a.Effect != effect || run.AccessoryUses > 0) return null;
        return a;
    }

    private static int Rank(MetaCatalog.Accessory a) => MetaProgress.AccessoryRank(a.Id);

    private static void Used(MetaCatalog.Accessory a, string toastKey = null)
    {
        if (RunTracker.Instance != null) RunTracker.Instance.AccessoryUses++;
        MetaBanner.Show(MetaCatalog.Icon(a.Icon), MetaUi.L("Meta_" + a.Id + "_Name"), MetaUi.L(toastKey ?? "Meta_" + a.Id + "_Toast", Rank(a)), a.Tint);
    }

    /// <summary>A skill gem reward: the first of the run is the accessory's gem, arriving at its rank's tier.</summary>
    public static GameObject PickSkillGem(GameObject rolled, List<GameObject> choices, out int tier)
    {
        tier = 0;
        MetaCatalog.Accessory a = Ready(MetaCatalog.AccessoryEffect.SkillGem);
        if (a == null) return rolled;

        GameObject wanted = FindGem(choices, a.Target);
        if (wanted == null && PersistentEquipment.Instance != null) wanted = FindGem(PersistentEquipment.Instance.masterGemDatabase, a.Target);
        if (wanted == null) return rolled;
        tier = Rank(a);
        Used(a);
        return wanted;
    }

    private static GameObject FindGem(List<GameObject> prefabs, string gemName)
    {
        if (prefabs == null) return null;
        foreach (GameObject p in prefabs)
        {
            if (p == null) continue;
            DraggableGem gem = p.GetComponentInChildren<DraggableGem>(true);
            if (gem != null && gem.LinkedGemData != null && gem.LinkedGemData.name == gemName) return p;
        }
        return null;
    }

    /// <summary>The first gauntlet chest the player opens: a Sigil puts its element among the two, at least as rare as
    /// its rank allows (Common, Rare, UltraRare).</summary>
    public static void ShapeGauntlets(GauntletInteractable chest)
    {
        if (chest.PossibleGauntlets == null || chest.PossibleGauntlets.Count < 2) return; // the tutorial's chest
        MetaCatalog.Accessory sigil = Ready(MetaCatalog.AccessoryEffect.Element);
        if (sigil == null || !System.Enum.TryParse(sigil.Target, out ElementType element)) return;

        GauntletRarity floor = (GauntletRarity)Mathf.Clamp(Rank(sigil) - 1, 0, (int)GauntletRarity.UltraRare);
        if (ElementOf(chest.GauntletPrefabA) == element)
        {
            if (chest.RarityA < floor) chest.RarityA = floor;
        }
        else
        {
            if (ElementOf(chest.GauntletPrefabB) != element)
            {
                GameObject match = FindGauntlet(chest.PossibleGauntlets, element);
                if (match == null && PersistentEquipment.Instance != null) match = FindGauntlet(PersistentEquipment.Instance.masterGauntletDatabase, element);
                if (match == null) return;
                chest.GauntletPrefabB = match;
            }
            if (chest.RarityB < floor) chest.RarityB = floor;
        }
        Used(sigil);
    }

    /// <summary>The Codex's Fortune page: each rank gives a chance for a rolled gauntlet to come up one rarity better.</summary>
    public static GauntletRarity Fortune(GauntletRarity rolled)
    {
        float chance = MetaCatalog.Amount(MetaCatalog.PageEffect.Fortune);
        if (rolled == GauntletRarity.UltraRare || Random.value >= chance) return rolled;
        return (GauntletRarity)((int)rolled + 1);
    }

    private static ElementType? ElementOf(GameObject gauntletPrefab)
    {
        if (gauntletPrefab == null) return null;
        GauntletManager m = gauntletPrefab.GetComponentInChildren<GauntletManager>(true);
        return m != null && m.LinkedGauntletData != null ? m.LinkedGauntletData.Element : (ElementType?)null;
    }

    private static GameObject FindGauntlet(List<GameObject> prefabs, ElementType element)
    {
        if (prefabs == null) return null;
        foreach (GameObject p in prefabs) if (ElementOf(p) == element) return p;
        return null;
    }

    /// <summary>The Gambler's Die, on every cleared room: a chance (20 / 25 / 33%) of a six, paying 30 / 45 / 60 ink.</summary>
    public static void RollTheDie(RunTracker run)
    {
        MetaCatalog.Accessory a = MetaCatalog.Worn;
        if (run == null || !run.Active || a == null || a.Effect != MetaCatalog.AccessoryEffect.Gamble) return;
        int rank = Rank(a);
        float chance = rank >= 3 ? 0.33f : rank == 2 ? 0.25f : 0.2f;
        if (Random.value >= chance) return;
        run.Jackpot(15 + 15 * rank);
        MetaBanner.Show(MetaCatalog.Icon(a.Icon), MetaUi.L("Meta_die_Name"), MetaUi.L("Meta_die_Toast", 15 + 15 * rank), a.Tint);
    }

    /// <summary>The Ferryman's Purse: Obols to spend from the first step of a run (40 / 80 / 130 by rank).</summary>
    public static int StartingObols()
    {
        MetaCatalog.Accessory a = MetaCatalog.Worn;
        if (a == null || a.Effect != MetaCatalog.AccessoryEffect.StartingObols) return 0;
        int rank = Rank(a);
        return rank >= 3 ? 130 : rank == 2 ? 80 : 40;
    }

    /// <summary>The Bookmark: more gems on a stat-gem reward (the first of each level at rank I, every one at II,
    /// two more on every one at III).</summary>
    public static int ExtraStatGems()
    {
        RunTracker run = RunTracker.Instance;
        MetaCatalog.Accessory a = MetaCatalog.Worn;
        if (run == null || !run.Active) return 0;
        bool firstHere = run.StatRewardsThisLevel == 0;
        run.StatRewardsThisLevel++;
        if (a == null || a.Effect != MetaCatalog.AccessoryEffect.MoreStatGems) return 0;
        int rank = Rank(a);
        int extra = rank >= 3 ? 2 : rank == 2 || firstHere ? 1 : 0;
        if (extra > 0) MetaBanner.Show(MetaCatalog.Icon(a.Icon), MetaUi.L("Meta_bookmark_Name"), MetaUi.L("Meta_bookmark_Toast", extra), a.Tint);
        return extra;
    }
}
