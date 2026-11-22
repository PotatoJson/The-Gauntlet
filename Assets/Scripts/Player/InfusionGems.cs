using System.Collections.Generic;
using UnityEngine;

/// <summary>Where infusion gems turn up: only for a player wearing a Guard or Swift gauntlet to put one in, and only in an
/// element that reacts with the other hand's.</summary>
public static class InfusionGems
{
    public const float RewardChance = 0.5f; // one of a reward board's gems is one

    /// <summary>One that would be of use now, or null: no such gauntlet, or the roll says no.</summary>
    public static GameObject Roll(float chance)
    {
        PlayerStatsManager stats = Object.FindFirstObjectByType<PlayerStatsManager>();
        if (stats == null || PersistentEquipment.Instance == null || Random.value >= chance) return null;
        RunTimeGauntlet worn = stats.WornStyle(GauntletStyle.Guard) ?? stats.WornStyle(GauntletStyle.Swift);
        if (worn == null) return null;

        ElementType other = stats.OtherElement(worn);
        var choices = new List<GameObject>();
        foreach (GameObject prefab in PersistentEquipment.Instance.masterGemDatabase)
        {
            DraggableGem gem = prefab != null ? prefab.GetComponentInChildren<DraggableGem>(true) : null;
            if (gem != null && gem.LinkedGemData is StatGemData data && data.IsInfusion && data.Infusion != other) choices.Add(prefab);
        }
        return choices.Count > 0 ? choices[Random.Range(0, choices.Count)] : null;
    }
}
