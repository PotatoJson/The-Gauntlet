using UnityEngine;
using System.Collections.Generic;
using System;

public class PlayerStatsManager : MonoBehaviour
{
    [Header("Base Stats")]
    public float BaseMaxHealth = 100f;
    public float BaseDamage = 10f;
    public float BaseStamina = 100f;
    public float BasePoiseDamage = 10f;
    public float BaseMaxPoise = 100f;
    public float BaseStaminaRegen = 60f;
    public float BaseStaminaDelay = 1.5f;
    public float BaseMana = 100f;
    public float BaseManaRegen = 1.2f; // per second (one 20-mana cast every ~17s)
    [HideInInspector] public float berserkerDamageMultiplier = 1f;


    [Header("Current Global Stats (Read Only)")]
    public float CurrentMaxHealth {get; private set;}
    public float CurrentDamage {get; private set;}
    public float CurrentStamina {get; private set;}
    public float CurrentPoiseDamage {get; private set;}
    public float CurrentMaxPoise {get; private set;}
    public float CurrentStaminaRegen {get; private set;}
    public float CurrentStaminaDelay {get; private set;}
    public float CurrentMana {get; private set;}
    public float CurrentManaRegen {get; private set;}

    public RunTimeGauntlet PrimaryGauntlet;
    public RunTimeGauntlet SecondaryGauntlet;

    [Header("Starter Equipment")]
    public GauntletData DefaultPrimary;
    public GauntletData DefaultSecondary;

    [Header("Dynamic Modifier Values")]
    // These store the SUM of all amounts found on equipped gems
    [HideInInspector] public float retaliationTotal = 0f;
    [HideInInspector] public float executionerTotal = 0f;
    [HideInInspector] public float manaOnKillTotal = 0f;

    //Dictionaries for different stats depending on stat bonus type
    private Dictionary<StatModifierType, float> _flatBonuses = new Dictionary<StatModifierType, float>();
    private Dictionary<StatModifierType, float> _percentBonuses = new Dictionary<StatModifierType, float>();

    // no need to link scripts becasue of events
    public event Action OnStatsCalculated;

    /// <summary>The gauntlet of this style being worn, on either hand (the right first), or null.</summary>
    public RunTimeGauntlet WornStyle(GauntletStyle style)
    {
        if (PrimaryGauntlet != null && PrimaryGauntlet.BaseGauntlet != null && PrimaryGauntlet.BaseGauntlet.Style == style) return PrimaryGauntlet;
        if (SecondaryGauntlet != null && SecondaryGauntlet.BaseGauntlet != null && SecondaryGauntlet.BaseGauntlet.Style == style) return SecondaryGauntlet;
        return null;
    }

    /// <summary>The element on the hand that isn't wearing this one: what Attunement in a Guard or Swift gauntlet draws on.</summary>
    public ElementType OtherElement(RunTimeGauntlet gauntlet)
    {
        RunTimeGauntlet other = gauntlet == PrimaryGauntlet ? SecondaryGauntlet : PrimaryGauntlet;
        return other != null ? other.Element : ElementType.Physical;
    }

    private void Awake()
    {

    }

    private void Start()
    {
        if(PrimaryGauntlet == null && DefaultPrimary != null)
        {
            PrimaryGauntlet = new RunTimeGauntlet(DefaultPrimary, EquipSlot.Primary);
        }
        if(SecondaryGauntlet == null && DefaultSecondary != null)
        {
            SecondaryGauntlet = new RunTimeGauntlet(DefaultSecondary, EquipSlot.Secondary);
        }
        RecalculateGlobalStats();
    }

    public void SyncWithUI(Transform primaryUIParent, Transform secondaryUIParent)
    {
        PrimaryGauntlet = BuildGauntletFromUI(primaryUIParent, EquipSlot.Primary);
        SecondaryGauntlet = BuildGauntletFromUI(secondaryUIParent, EquipSlot.Secondary);
        RecalculateGlobalStats();
    }

    private RunTimeGauntlet BuildGauntletFromUI(Transform uiParent, EquipSlot slotContext)
    {
        if (uiParent == null) return null;

        // Use true to find the GauntletManager even if the UI is hidden!
        GauntletManager gManager = uiParent.GetComponentInChildren<GauntletManager>(true);
        if(gManager == null || gManager.LinkedGauntletData == null) return null;

        //create the actual gauntlet from data
        RunTimeGauntlet newGauntlet = new RunTimeGauntlet(gManager.LinkedGauntletData, slotContext);

        if (gManager.SkillSlot != null)
        {
            SkillSlotManager skillSlot = gManager.SkillSlot.GetComponent<SkillSlotManager>();
            if (skillSlot != null)
            {
                // Find the gem even if the slot is inactive or the gem itself is disabled
                DraggableGem skillGem = gManager.SkillSlot.GetComponentInChildren<DraggableGem>(true);
                if (skillGem != null)
                {
                    newGauntlet.ActiveSkillGem = skillGem.LinkedGemData as SkillGemData;
                    newGauntlet.ActiveSkillTier = skillGem.Tier;
                }
                else
                {
                    newGauntlet.ActiveSkillGem = null;
                }
            }
        }

        DraggableGem infusion = gManager.InfusionSlot != null ? gManager.InfusionSlot.GetComponentInChildren<DraggableGem>(true) : null;
        if (infusion != null && infusion.LinkedGemData is StatGemData infusionData && infusionData.IsInfusion)
        {
            newGauntlet.InfusionGem = infusionData;
            newGauntlet.InfusionGemTier = infusion.Tier;
        }

        for (int i = 0; i < gManager.currentActiveSlots; i++)
        {
            if (i >= gManager.fingerSlots.Count) break;

            Transform slot = gManager.fingerSlots[i].transform;
            // Again, use true to find gems in hidden UI
            DraggableGem gemUI = slot.GetComponentInChildren<DraggableGem>(true);

            //check for valid gem
            if(gemUI != null && gemUI.LinkedGemData is StatGemData statGem)
            {
                if(newGauntlet.SocketedStatGems != null && i < newGauntlet.SocketedStatGems.Length)
                {
                    newGauntlet.SocketedStatGems[i] = statGem;
                    newGauntlet.SocketedGemTiers[i] = gemUI.Tier;
                }
                else
                {
                    Debug.LogError($"[Backend Mismatch] UI slot {i} has a gem, but the backend array only has room for {newGauntlet.SocketedStatGems?.Length}! Check RunTimeGauntlet.cs");
                }
            }
        }
        return newGauntlet;
    }

    public void RecalculateGlobalStats()
    {
        _flatBonuses.Clear();
        _percentBonuses.Clear();

        ExtractGemModifiers();
        CalculateOffensiveStats();
        CalculateDefensiveStats();
        CalculateUtilityStats();

        OnStatsCalculated?.Invoke();
    }

    private void ExtractGemModifiers()
    {
        List<GemModifier> allMods = new List<GemModifier>();

        if (PrimaryGauntlet != null) allMods.AddRange(PrimaryGauntlet.GetAllActiveModifiers());
        if (SecondaryGauntlet != null) allMods.AddRange(SecondaryGauntlet.GetAllActiveModifiers());

        // The Codex pages inscribed in the hub count as gems nobody can take off.
        allMods.AddRange(MetaBonuses());

        retaliationTotal = 0f;
        executionerTotal = 0f;
        manaOnKillTotal = 0f;
        Debug.Log($"[Backend Check] The Stats Manager found {allMods.Count} total modifiers equipped!");
        foreach (GemModifier mod in allMods)
        {
            if (mod.StatType == StatModifierType.Retaliation)
            {
                retaliationTotal += mod.Amount; // Sums up for multiple gems
                continue;
            }
            if (mod.StatType == StatModifierType.Executioner)
            {
                executionerTotal += mod.Amount;
                continue;
            }
            if (mod.StatType == StatModifierType.ManaOnKill)
            {
                manaOnKillTotal += mod.Amount;
                continue;
            }

            // Sort them into the correct dictionary based on their Math Type
            if (mod.MathType == ModifierMathType.Flat)
            {
                if (_flatBonuses.ContainsKey(mod.StatType)) _flatBonuses[mod.StatType] += mod.Amount;
                else _flatBonuses.Add(mod.StatType, mod.Amount);
            }
            else if (mod.MathType == ModifierMathType.Percentage)
            {
                // Note: Percentages usually stack additively in RPGs (e.g., two 10% buffs = +20% total, not 1.1 * 1.1)
                // So an "Amount" of 0.1 means +10%
                if (_percentBonuses.ContainsKey(mod.StatType)) _percentBonuses[mod.StatType] += mod.Amount;
                else _percentBonuses.Add(mod.StatType, mod.Amount);
            }
        }
    }

    private static IEnumerable<GemModifier> MetaBonuses()
    {
        float health = MetaCatalog.Amount(MetaCatalog.PageEffect.MaxHealth);
        float damage = MetaCatalog.Amount(MetaCatalog.PageEffect.Damage);
        float stamina = MetaCatalog.Amount(MetaCatalog.PageEffect.Stamina);
        float mana = MetaCatalog.Amount(MetaCatalog.PageEffect.Mana);
        if (health > 0f) yield return new GemModifier { StatType = StatModifierType.MaxHealth, MathType = ModifierMathType.Flat, Amount = health };
        if (damage > 0f) yield return new GemModifier { StatType = StatModifierType.PhysicalDamage, MathType = ModifierMathType.Percentage, Amount = damage };
        if (stamina > 0f) yield return new GemModifier { StatType = StatModifierType.MaxStamina, MathType = ModifierMathType.Flat, Amount = stamina };
        if (mana > 0f) yield return new GemModifier { StatType = StatModifierType.MaxMana, MathType = ModifierMathType.Flat, Amount = mana };
        // And what was given to the blood altar, for the rest of the run.
        foreach (GemModifier pact in BloodAltarUI.PactModifiers()) yield return pact;
    }

    /// <summary>What a blow from one hand does: its own gauntlet's damage, and everything that adds to the player's (gems,
    /// the Codex, the Berserker gem).</summary>
    public float DamageOf(bool right)
    {
        RunTimeGauntlet gauntlet = right ? PrimaryGauntlet : SecondaryGauntlet;
        float damage = BaseDamage + (gauntlet != null && gauntlet.BaseGauntlet != null ? gauntlet.BaseGauntlet.Damage : 0f);
        return (damage + GetFlatBonus(StatModifierType.PhysicalDamage)) * GetPercentMultiplier(StatModifierType.PhysicalDamage) * berserkerDamageMultiplier * DamageTuning;
    }

    /// <summary>Every blow the player deals goes through DamageOf (punches, skills, the bow, Guard bursts, and the reactions
    /// built from them), so this one number tunes it all.</summary>
    private const float DamageTuning = 0.85f;

    /// <summary>The element both hands share, which resonates (<see cref="AttackPassive.Resonant"/>), or Physical for none.</summary>
    public ElementType Resonance
    {
        get
        {
            if (PrimaryGauntlet == null || SecondaryGauntlet == null) return ElementType.Physical;
            return PrimaryGauntlet.Element == SecondaryGauntlet.Element ? PrimaryGauntlet.Element : ElementType.Physical;
        }
    }

    private void CalculateOffensiveStats()
    {
        // 1. Get Base from Player + Gauntlet
        float primaryWeaponPoise = (PrimaryGauntlet != null && PrimaryGauntlet.BaseGauntlet != null) ? PrimaryGauntlet.BaseGauntlet.PoiseDamage : 0f;

        float totalPoiseDamage = BasePoiseDamage + primaryWeaponPoise;

        // 2. Add Flat Gem Bonuses
        totalPoiseDamage += GetFlatBonus(StatModifierType.PoiseDamage);

        // 3. Multiply by Persistent Gem Percentages (e.g., a gem that gives a permanent +10% damage)
        totalPoiseDamage *= GetPercentMultiplier(StatModifierType.PoiseDamage);

        // 4. Finalize. Damage is each hand's own (DamageOf); the right's stands for the player's.
        CurrentDamage = DamageOf(true);
        CurrentPoiseDamage = totalPoiseDamage;
    }

    private void CalculateDefensiveStats()
    {
        float totalHealth = BaseMaxHealth;

        totalHealth += GetFlatBonus(StatModifierType.MaxHealth);
        totalHealth *= GetPercentMultiplier(StatModifierType.MaxHealth);

        // Example of adding a Vanguard Gem (Damage reduction) logic here later!

        CurrentMaxHealth = totalHealth;
    }

    private void CalculateUtilityStats()
    {
        float totalStamina = BaseStamina;
        float totalPoise = BaseMaxPoise;
        float totalDelay = BaseStaminaDelay;
        float totalRecovery = BaseStaminaRegen;

        totalDelay += GetFlatBonus(StatModifierType.StaminaDelay);
        totalDelay *= GetPercentMultiplier(StatModifierType.StaminaDelay);

        totalRecovery += GetFlatBonus(StatModifierType.StaminaRecovery);
        totalRecovery *= GetPercentMultiplier(StatModifierType.StaminaRecovery);

        // Prevent the delay from accidentally going below 0 seconds!
        CurrentStaminaDelay = Mathf.Max(0f, totalDelay);
        CurrentStaminaRegen = totalRecovery;

        totalStamina += GetFlatBonus(StatModifierType.MaxStamina);
        totalStamina *= GetPercentMultiplier(StatModifierType.MaxStamina);

        totalPoise += GetFlatBonus(StatModifierType.MaxPoise);
        totalPoise *= GetPercentMultiplier(StatModifierType.MaxPoise);

        CurrentStamina = totalStamina;
        CurrentMaxPoise = totalPoise;

        CurrentMana = (BaseMana + GetFlatBonus(StatModifierType.MaxMana)) * GetPercentMultiplier(StatModifierType.MaxMana);
        CurrentManaRegen = (BaseManaRegen + GetFlatBonus(StatModifierType.ManaRegen)) * GetPercentMultiplier(StatModifierType.ManaRegen);
    }

    private float GetFlatBonus(StatModifierType statType)
    {
        if (_flatBonuses.TryGetValue(statType, out float bonus))
        {
            return bonus;
        }
        return 0f;
    }

    private float GetPercentMultiplier(StatModifierType statType)
    {
        // Returns a ready-to-multiply format.
        // Example: If the dictionary holds 0.2 (representing 20%), this returns 1.2f.
        if (_percentBonuses.TryGetValue(statType, out float percent))
        {
            return 1f + percent;
        }
        return 1f; // If no percentage modifier, multiplying by 1 changes nothing.
    }
}
