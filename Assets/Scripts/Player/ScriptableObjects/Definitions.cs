using UnityEngine;
/*-- Used for goblal enums that will be used by other scripts (mainly Scriptable Objects) --*/

public enum ModifierMathType
{
    Flat,
    Percentage
}

public enum GauntletRarity
{
    Common,
    Rare,
    UltraRare
}

public enum ElementType
{
    Physical,
    Fire,
    Ice,
    Earth,
    Wind,
    Lightning
}

/// <summary>How a gauntlet fights, where that isn't the usual punches and roll. Assets store this by number: append only.</summary>
public enum GauntletStyle
{
    Normal,
    Guard, // no roll: blocks and parries (PlayerGuard)
    Swift, // quick jabs and a quick step, no heavy attack (PlayerCombat, PlayerMovement)
    // The rest change only the hand they're on (PlayerCombat):
    Siege,      // no light punch: every press charges, which nothing breaks; a full charge sends out a shockwave
    Tether,     // no punches: held, it aims a chain that pulls small enemies in (stunned) and the player to big ones
    Conduit,    // weaker punches that give back mana; a skill cast from it goes off twice
    Comet,      // hits as hard as the player was just moving fast
    Bloodbound, // punches cost health, not stamina; hits heal, and land harder the lower the health
}

public enum EquipSlot
{
    Primary,
    Secondary,
    None
}

public enum StatModifierType
{
    //passives Calculated once and applied
    PhysicalDamage,
    PoiseDamage,
    MaxHealth,
    MaxStamina,
    MaxPoise,
    HealthRegen,
    CritChance,
    LifeSteal,
    StaminaDelay, //same gem
    StaminaRecovery, //same gem

    //Stat Flags (checked during specific events) These are examples and subject to change
    //These will require more interconnected code within the player scripts so for now these are on the backburner
    //maybe a milestone 3 task ?????
    DamageTakeMult, //+10% damage taken
    HeavyHitStamRestore, //stamina restored on succesful heavy attacks
    DodgeIFrameBonus, //increased I frames on dodge
    ParryAttackBuff, //LOL no parry yet but this could be cool
    Retaliation, //Damage Increases as health lowers
    Executioner, //Killing an enemy gives stamina back

    // Appended last: gem assets store this enum by number, so never insert above.
    MaxMana,
    ManaRegen,
    ManaOnKill, //Killing an enemy gives mana back
}

public enum SkillCategory
{
    AOE,
    Projectile,
    Buff,
    Parry,
    Wave,
    Cleave,
    Bow, // a toggle, not a cast: the gauntlet becomes a bow (PlayerBow). Appended last: assets store this by number.
}

public class Definitions : MonoBehaviour
{
    
}
