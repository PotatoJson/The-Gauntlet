using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Stat Gem", menuName = "Items/Gems/Stat Gem")]
public class StatGemData : GemData
{
    [Header("Stat Bonuses")]
    public List<GemModifier> Modifiers = new List<GemModifier>();

    [Header("Infusion")]
    [Tooltip("An infusion gem: gives the Guard or Swift gauntlet it sits in this element (Physical = not an infusion). " +
             "It fits no other gauntlet, and only one of them fits in any.")]
    public ElementType Infusion;

    public bool IsInfusion => Infusion != ElementType.Physical;

    [Header("Cursed Properties")]
    public bool IsCursed;
    //add more logic here when we have more info on curses
}
