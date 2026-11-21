using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;

/// <summary>
/// The shrine's upgrade screen: every gem the player has equipped, each on a stone altar; pick one (it catches fire)
/// and raise it a tier. Using it spends the shrine. The peddler sells the same rite (<see cref="OpenForPurchase"/>):
/// it's paid for only once a gem has actually been raised.
/// </summary>
public class ShrineUpgradeUI : HellScreen
{
    private static ShrineUpgradeUI _instance;

    public static bool IsOpen => _instance != null && Current == _instance;

    private static LocalizedString L(string key) => new LocalizedString("Gem", key);

    public static void Open(ShrineInteractable shrine) => Show(shrine, null);

    /// <summary>The peddler's polish: <paramref name="onUpgraded"/> runs (and takes the payment) when a gem is raised.</summary>
    public static void OpenForPurchase(System.Action onUpgraded) => Show(null, onUpgraded);

    private static void Show(ShrineInteractable shrine, System.Action onUpgraded)
    {
        if (InventoryManager.Instance == null)
        {
            Debug.LogWarning("[Shrine] The inventory isn't available, so the shrine screen can't open.");
            return;
        }
        if (_instance == null) _instance = Create<ShrineUpgradeUI>("[Shrine]", "hell_frame", new Vector2(1400, 820));
        _instance._shrine = shrine;
        _instance._onUpgraded = onUpgraded;
        _instance.Refill();
        _instance.OpenScreen();
    }

    private class Card
    {
        public DraggableGem Gem;
        public Altar Altar;
    }

    private ShrineInteractable _shrine;
    private System.Action _onUpgraded;
    private readonly List<Card> _cards = new List<Card>();
    private Card _selected, _hovered;
    private bool _finishing;

    private RectTransform _row;
    private UnityEngine.UI.Button _upgrade;
    private TMP_Text _upgradeLabel, _closeLabel;

    protected override void BuildContents()
    {
        _row = MetaUi.Rect("Altars", Panel, new Vector2(1240, 400));
        _row.anchoredPosition = new Vector2(0, 20);

        _upgrade = MetaUi.Button("Upgrade", Panel, new Vector2(-170, -300), new Vector2(300, 84), "btn_seal", out _upgradeLabel, 32);
        _upgrade.onClick.AddListener(ConfirmUpgrade);
        UnityEngine.UI.Button close = MetaUi.Button("Close", Panel, new Vector2(170, -300), new Vector2(300, 84), "btn_paper", out _closeLabel, 32);
        _closeLabel.color = MetaUi.InkBrown;
        close.onClick.AddListener(Close);
    }

    private void Refill()
    {
        _finishing = false;
        Title.text = L("Shrine_Title").GetLocalizedString();
        Sub.text = MetaUi.L(_onUpgraded != null ? "Meta_Polish_Sub" : "Meta_Shrine_Sub");
        _upgradeLabel.text = L("Shrine_Upgrade").GetLocalizedString();
        _closeLabel.text = L("Shrine_Close").GetLocalizedString();

        foreach (Card c in _cards) if (c.Altar.Plate != null) Destroy(c.Altar.Plate.gameObject);
        _cards.Clear();
        _selected = _hovered = null;

        InventoryManager inv = InventoryManager.Instance;
        var gems = new List<DraggableGem>();
        CollectGems(inv.primaryGauntlet, gems);
        CollectGems(inv.secondaryGauntlet, gems);
        gems.RemoveAll(g => g == null || g.Tier >= DraggableGem.MaxTier);

        float w = gems.Count > 5 ? 190f : 220f, gap = 18f;
        float total = gems.Count * w + Mathf.Max(0, gems.Count - 1) * gap;
        float x = -total / 2f + w / 2f;
        foreach (DraggableGem gem in gems)
        {
            Altar a = MakeAltar(_row, new Vector2(x, 0), new Vector2(w, 380));
            x += w + gap;
            a.Icon.sprite = gem.gemIcon;
            a.Name.text = gem.gemName.GetLocalizedString();
            int tier = gem.Tier;
            a.Body.text = $"<color=#{ColorUtility.ToHtmlStringRGB(GemTierInfo.TierColor(tier))}>{GemTierInfo.Label(tier)}</color>\n" +
                          $"\n<color=#ff8a3a>></color> <color=#{ColorUtility.ToHtmlStringRGB(GemTierInfo.TierColor(tier + 1))}>{GemTierInfo.Label(tier + 1)}</color>";
            a.Body.alignment = TextAlignmentOptions.Center;
            a.Foot.text = "";
            var card = new Card { Gem = gem, Altar = a };
            PreviewAndChoose(a.Plate.gameObject, () => { _hovered = card; Paint(); }, () => { if (_hovered == card) _hovered = null; Paint(); }, () => Select(card));
            _cards.Add(card);
        }

        Hint.text = L(_cards.Count > 0 ? "Shrine_Hint" : "Shrine_NoGems").GetLocalizedString();
        Paint();
    }

    protected override void OnOpened()
    {
        if (EventSystem.current != null && _cards.Count > 0 && InputHelper.IsGamepadLastUsed())
            EventSystem.current.SetSelectedGameObject(_cards[0].Altar.Plate.gameObject);
    }

    private static void CollectGems(Transform gauntletContainer, List<DraggableGem> into)
    {
        if (gauntletContainer == null) return;
        GauntletManager gm = gauntletContainer.GetComponentInChildren<GauntletManager>(true);
        if (gm == null) return;

        for (int i = 0; i < gm.fingerSlots.Count && i < gm.currentActiveSlots; i++)
        {
            if (gm.fingerSlots[i] == null) continue;
            DraggableGem g = gm.fingerSlots[i].GetComponentInChildren<DraggableGem>(true);
            if (g != null) into.Add(g);
        }

        if (gm.SkillSlot != null)
        {
            SkillSlotManager skill = gm.SkillSlot.GetComponent<SkillSlotManager>();
            DraggableGem g = skill != null ? skill.GetEquippedSkillGem() : gm.SkillSlot.GetComponentInChildren<DraggableGem>(true);
            if (g != null) into.Add(g);
        }
    }

    private void Select(Card card)
    {
        if (_finishing) return;
        if (_selected != card) FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Click");
        _selected = card;
        Paint();
    }

    private void Paint()
    {
        foreach (Card c in _cards) Light(c.Altar, c == _selected, c == _hovered);
        _upgrade.interactable = _selected != null && !_finishing;
    }

    private void ConfirmUpgrade()
    {
        if (_selected == null || _selected.Gem == null || _finishing) return;

        DraggableGem gem = _selected.Gem;
        gem.Tier++;
        gem.PlayMergeFeedback();
        MetaSounds.Play(MetaSounds.Inscribe);
        StartCoroutine(Splash(_selected.Altar.Icon.rectTransform, Ember));
        StartCoroutine(Pop(_selected.Altar.Plate.transform, 0.12f));

        InventoryManager inv = InventoryManager.Instance;
        PlayerStatsManager stats = FindFirstObjectByType<PlayerStatsManager>();
        if (stats != null && inv != null) stats.SyncWithUI(inv.primaryGauntlet, inv.secondaryGauntlet);

        // Write it to the backpack now, so the new tier is still there after the next level loads.
        if (PersistentEquipment.Instance != null && inv != null) PersistentEquipment.Instance.SaveEquipment(inv);

        if (_shrine != null) _shrine.CompleteUse();
        _onUpgraded?.Invoke();
        _onUpgraded = null;

        int tier = gem.Tier;
        _selected.Altar.Body.text = $"<color=#{ColorUtility.ToHtmlStringRGB(GemTierInfo.TierColor(tier))}>{GemTierInfo.Label(tier)}</color>";
        StartCoroutine(FinishRoutine());
    }

    private IEnumerator FinishRoutine()
    {
        _finishing = true;
        Paint();
        Hint.text = L("Shrine_Done").GetLocalizedString();
        for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime) yield return null;
        Close();
    }
}
