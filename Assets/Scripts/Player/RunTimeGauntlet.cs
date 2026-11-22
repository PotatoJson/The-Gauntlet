using UnityEngine;
using System.Collections.Generic;

public class RunTimeGauntlet
{
    public GauntletData BaseGauntlet;
    public EquipSlot CurrentSlot = EquipSlot.None;
    //gem sockets
    public StatGemData[] SocketedStatGems;
    public int[] SocketedGemTiers; // parallel to SocketedStatGems; a gem's modifiers are multiplied by its tier
    public SkillGemData ActiveSkillGem;
    public int ActiveSkillTier = 1; // the skill gem's tier; scales skill damage

    /// <summary>The element it strikes with: an infusion gem's, or its own.</summary>
    public ElementType Element
    {
        get
        {
            int i = InfusionSlot;
            return i >= 0 ? SocketedStatGems[i].Infusion : BaseGauntlet != null ? BaseGauntlet.Element : ElementType.Physical;
        }
    }

    /// <summary>The tier of the infusion gem in it, or 0 for none.</summary>
    public int InfusionTier
    {
        get
        {
            int i = InfusionSlot;
            return i >= 0 ? Mathf.Max(1, SocketedGemTiers[i]) : 0;
        }
    }

    private int InfusionSlot => System.Array.FindIndex(SocketedStatGems, gem => gem != null && gem.IsInfusion);

    public RunTimeGauntlet(GauntletData gauntletData, EquipSlot initialSlot)
    {
        BaseGauntlet = gauntletData;
        CurrentSlot = initialSlot;

        //always creating an array based on the max number of slots to prevent gems from being destroyed
        //if we allow the player to swap gauntlets back and forth.
        SocketedStatGems = new StatGemData[5];
        SocketedGemTiers = new int[5];
    }

    //Hand gem slot Restriction logic
    public List<StatGemData> GetActiveStatGems()
    {
        List<StatGemData> activeGems = new List<StatGemData>();

        for(int i = 0; i < SocketedStatGems.Length; i++)
        {
            if(SocketedStatGems[i] != null) activeGems.Add(SocketedStatGems[i]);
        }
        return activeGems;
    }

    public List<GemModifier> GetAllActiveModifiers()
    {
        List<GemModifier> allMods = new List<GemModifier>();
        
        for(int i = 0; i < SocketedStatGems.Length; i++)
        {
            if(SocketedStatGems[i] == null) continue;

            int tier = Mathf.Max(1, SocketedGemTiers[i]);
            foreach(GemModifier mod in SocketedStatGems[i].Modifiers)
            {
                GemModifier scaled = mod;
                scaled.Amount *= tier;
                allMods.Add(scaled);
            }
        }

        if(CurrentSlot == EquipSlot.Primary && BaseGauntlet.InherentPassives != null)
        {
            allMods.AddRange(BaseGauntlet.InherentPassives);
        }
        return allMods;
    }

    /*public int GetCurrentDamage()
    {
        float gemBonus = GetTotalStatBonus(StatModifierType.PhysicalDamage);
        return BaseGauntlet.Damage + Mathf.RoundToInt(gemBonus);
    }
    public int GetCurrentPoise()
    {
        float gemBonus = GetTotalStatBonus(StatModifierType.PoiseDamage);
        return BaseGauntlet.PoiseDamage + Mathf.RoundToInt(gemBonus);
    }*/

    //This will be used by UI when swapping gauntlets
    public StatGemData[] ExtractAllGems()
    {
        StatGemData[] extractedGems = (StatGemData[])SocketedStatGems.Clone();
        //Clear current gauntlet's gems
        for(int i = 0; i < SocketedStatGems.Length; i++)
        {
            SocketedStatGems[i] = null;
            SocketedGemTiers[i] = 0;
        }
        return extractedGems;
    }
}
