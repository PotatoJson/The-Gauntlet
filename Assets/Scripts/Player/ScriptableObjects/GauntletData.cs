using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Gauntlet", menuName = "Items/Gauntlet")]
public class GauntletData : BaseItemData
{
    [Header("Combat Stats")]
    public int Damage;
    public int PoiseDamage;

    [Header("Identity")]
    //see definitions script for list of Rarities/Elements
    public GauntletRarity Rarity;
    public ElementType Element;

    [Tooltip("Worn on either hand, it changes how the player fights")]
    public GauntletStyle Style;

    [Tooltip("No longer found in a run or listed in the Compendium; kept so a save wearing it still loads")]
    public bool Retired;

    /// <summary>What its texts are filed under: Meta_Gauntlet_(this), Meta_GauntletDesc_(this).</summary>
    public string Key => Style != GauntletStyle.Normal ? Style.ToString() : Element.ToString();

    [Header("Inherent Passives in Gauntlets")]
    [Tooltip("These buffs/debuffs ONLY apply if this gauntlet is in the Primary Slot")]
    public List<GemModifier> InherentPassives = new List<GemModifier>();

    [Header("Socket Settings")]
    public int MaxPrimaryGemSlots;
    public int MaxSecondaryGemSlots;
    public bool HasSkillSlot;

}
