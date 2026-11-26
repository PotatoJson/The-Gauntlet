using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The blood altar in the rest stop before Brutus, kept by the ronin (<see cref="LobbyInteractable.Kind.Ronin"/>): give
/// up part of the knight's health, mana or stamina for the rest of the run, for something stronger. One offering a run.
/// Health: one gem up a tier (the shrine's screen; the price is taken only once a gem has risen). Mana: +20% damage.
/// Stamina: the next gauntlet chest offers Rare or better.
/// </summary>
public class BloodAltarUI : HellScreen
{
    private static readonly RunTracker.Pact[] Offers = { RunTracker.Pact.Health, RunTracker.Pact.Mana, RunTracker.Pact.Stamina };
    private const float HealthCut = 0.25f, ManaCut = 0.40f, StaminaCut = 0.30f, DamageGain = 0.20f;
    public const string SacrificeSound = "event:/NPC/Ronin_Sacrifice";
    private static readonly Color Blood = new Color(0.85f, 0.08f, 0.1f);

    private static BloodAltarUI _instance;

    private class Slot
    {
        public RunTracker.Pact Pact;
        public Altar Altar;
    }

    private readonly List<Slot> _slots = new List<Slot>();
    private Slot _selected, _hovered;
    private Button _offer;
    private TMP_Text _offerLabel, _leaveLabel;
    private bool _finishing;

    public static void Open()
    {
        if (_instance == null) _instance = Create<BloodAltarUI>("[Blood Altar]", "hell_frame", new Vector2(1200, 840));
        _instance._selected = _instance._hovered = null;
        _instance._finishing = false;
        _instance.Refresh();
        _instance.OpenScreen();
    }

    /// <summary>What the offering does to the knight, for PlayerStatsManager (like a gem nobody can take off).</summary>
    public static IEnumerable<GemModifier> PactModifiers()
    {
        switch (RunTracker.Instance != null ? RunTracker.Instance.BloodPact : RunTracker.Pact.None)
        {
            case RunTracker.Pact.Health:
                yield return Percent(StatModifierType.MaxHealth, -HealthCut);
                break;
            case RunTracker.Pact.Mana:
                yield return Percent(StatModifierType.MaxMana, -ManaCut);
                yield return Percent(StatModifierType.PhysicalDamage, DamageGain);
                break;
            case RunTracker.Pact.Stamina:
                yield return Percent(StatModifierType.MaxStamina, -StaminaCut);
                break;
        }
    }

    private static GemModifier Percent(StatModifierType stat, float amount) =>
        new GemModifier { StatType = stat, MathType = ModifierMathType.Percentage, Amount = amount };

    private static bool Spent => RunTracker.Instance != null && RunTracker.Instance.BloodPact != RunTracker.Pact.None;

    protected override void BuildContents()
    {
        for (int i = 0; i < Offers.Length; i++)
        {
            Altar a = MakeAltar(Panel, new Vector2(-340 + i * 340, 15), new Vector2(300, 400));
            var s = new Slot { Pact = Offers[i], Altar = a };
            a.Icon.sprite = MetaUi.Sprite(s.Pact == RunTracker.Pact.Health ? "page_vitality" : s.Pact == RunTracker.Pact.Mana ? "page_wellspring" : "page_endurance");
            PreviewAndChoose(a.Plate.gameObject, () => { _hovered = s; Paint(); }, () => { if (_hovered == s) _hovered = null; Paint(); }, () => Choose(s));
            _slots.Add(s);
        }

        _offer = MetaUi.Button("Offer", Panel, new Vector2(-170, -305), new Vector2(300, 84), "btn_seal", out _offerLabel, 32);
        _offer.onClick.AddListener(Offer);
        Button leave = MetaUi.Button("Leave", Panel, new Vector2(170, -305), new Vector2(300, 84), "btn_paper", out _leaveLabel, 32);
        _leaveLabel.color = MetaUi.InkBrown;
        leave.onClick.AddListener(Close);
    }

    private void Refresh()
    {
        Title.text = MetaUi.L("Meta_Altar_Title");
        Sub.text = MetaUi.L("Meta_Altar_Sub");
        _offerLabel.text = MetaUi.L("Meta_Altar_Offer");
        _leaveLabel.text = MetaUi.L("Meta_Altar_Leave");
        foreach (Slot s in _slots)
        {
            bool taken = RunTracker.Instance != null && RunTracker.Instance.BloodPact == s.Pact;
            s.Altar.Name.text = MetaUi.L("Meta_Pact_" + s.Pact);
            s.Altar.Body.text = MetaUi.L("Meta_PactDesc_" + s.Pact);
            s.Altar.Foot.text = MetaUi.L(taken ? "Meta_Altar_Taken" : "Meta_PactCost_" + s.Pact);
            s.Altar.Foot.color = taken ? MetaUi.Gold : new Color(1f, 0.45f, 0.4f);
            s.Altar.Icon.color = Spent && !taken ? new Color(0.45f, 0.42f, 0.42f) : Color.white;
        }
        Paint();
    }

    private void Choose(Slot s)
    {
        if (_finishing) return;
        if (_selected != s) FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Click");
        _selected = s;
        Paint();
    }

    private void Paint()
    {
        foreach (Slot s in _slots) Light(s.Altar, s == _selected, s == _hovered);
        _offer.interactable = _selected != null && !Spent && !_finishing;
        Hint.text = MetaUi.L(Spent ? "Meta_Altar_Spent" : "Meta_Altar_Hint");
    }

    protected override void OnOpened()
    {
        if (EventSystem.current != null && InputHelper.IsGamepadLastUsed()) EventSystem.current.SetSelectedGameObject(_slots[0].Altar.Plate.gameObject);
    }

    private void Offer()
    {
        Slot s = _selected;
        if (s == null || Spent || _finishing || RunTracker.Instance == null) return;

        // Health buys a gem's tier: off to the shrine's screen, which seals the offering once a gem has risen.
        if (s.Pact == RunTracker.Pact.Health)
        {
            ShrineUpgradeUI.OpenForPurchase(() => Seal(RunTracker.Pact.Health));
            return;
        }

        Seal(s.Pact);
        StartCoroutine(Splash(s.Altar.Icon.rectTransform, Blood));
        StartCoroutine(Pop(s.Altar.Plate.transform, 0.12f));
        StartCoroutine(Finish());
    }

    // Taken from the knight for the rest of the run.
    private static void Seal(RunTracker.Pact pact)
    {
        RunTracker.Instance.MakePact(pact);
        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        InventoryManager inv = InventoryManager.Instance;
        if (stats != null && inv != null) stats.SyncWithUI(inv.primaryGauntlet, inv.secondaryGauntlet);
        PlayerHealth p = FindFirstObjectByType<PlayerHealth>();
        FMODUnity.RuntimeManager.PlayOneShot(SacrificeSound, p != null ? p.transform.position : Vector3.zero);
        SteamAchievements.Unlock(SteamAchievements.BloodPrice);
    }

    private IEnumerator Finish()
    {
        _finishing = true;
        Refresh();
        for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime) yield return null;
        Close();
    }
}
