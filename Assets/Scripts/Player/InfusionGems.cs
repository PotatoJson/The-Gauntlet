using System.Collections.Generic;
using UnityEngine;

/// <summary>Where infusion gems turn up: on a reward board, for anyone wearing a gauntlet to put one on the wrist of.</summary>
public static class InfusionGems
{
    public const float RewardChance = 0.5f; // one of a reward board's gems is one

    /// <summary>One of any element, or null: no gauntlet worn, or the roll says no.</summary>
    public static GameObject Roll(float chance)
    {
        PlayerStatsManager stats = Object.FindFirstObjectByType<PlayerStatsManager>();
        if (stats == null || PersistentEquipment.Instance == null || Random.value >= chance) return null;
        if (stats.PrimaryGauntlet == null && stats.SecondaryGauntlet == null) return null;

        var choices = new List<GameObject>();
        foreach (GameObject prefab in PersistentEquipment.Instance.masterGemDatabase)
        {
            DraggableGem gem = prefab != null ? prefab.GetComponentInChildren<DraggableGem>(true) : null;
            if (gem != null && gem.LinkedGemData is StatGemData data && data.IsInfusion) choices.Add(prefab);
        }
        return choices.Count > 0 ? choices[Random.Range(0, choices.Count)] : null;
    }
}
