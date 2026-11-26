using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The peddler's wares, bought with Obols (the run's money, see <see cref="RunTracker.Obols"/>): a draught (+1 potion),
/// a salve (heals half), a cache of stat gems (pick one) and a polish (one gem up a tier, paid when it's done). Each
/// sells once per peddler; prices climb with the depth. Click a ware to choose it, then Buy.
/// </summary>
public class ShopUI : HellScreen
{
    public enum Ware { Draught, Salve, Cache, Polish }

    private static readonly Ware[] Wares = { Ware.Draught, Ware.Salve, Ware.Cache, Ware.Polish };
    private static readonly int[] BasePrice = { 20, 25, 55, 85 };

    private static ShopUI _instance;
    public static bool IsOpen => _instance != null && Current == _instance;

    private class Slot
    {
        public Ware Ware;
        public Altar Altar;
        public int Price;
    }

    private readonly List<Slot> _slots = new List<Slot>();
    private Slot _selected, _hovered;
    private ShopInteractable _peddler;
    private Button _buy;
    private TMP_Text _buyLabel, _leaveLabel, _purse;
    private Image _purseIcon;

    public static void Open(ShopInteractable peddler)
    {
        if (_instance == null) _instance = Create<ShopUI>("[Peddler]", "hell_frame", new Vector2(1500, 840));
        _instance._peddler = peddler;
        _instance._selected = _instance._hovered = null;
        _instance.Refresh();
        _instance.OpenScreen();
    }

    public static int Price(Ware w)
    {
        int depth = RunTracker.Instance != null ? Mathf.Max(1, RunTracker.Instance.Depth) : 1;
        float scaled = BasePrice[(int)w] * (1f + 0.3f * (depth - 1));
        return Mathf.RoundToInt(scaled / 5f) * 5;
    }

    protected override void BuildContents()
    {
        for (int i = 0; i < Wares.Length; i++)
        {
            Altar a = MakeAltar(Panel, new Vector2(-495 + i * 330, 15), new Vector2(290, 400));
            var s = new Slot { Ware = Wares[i], Altar = a };
            a.Icon.sprite = Icon(s.Ware);
            PreviewAndChoose(a.Plate.gameObject, () => { _hovered = s; Paint(); }, () => { if (_hovered == s) _hovered = null; Paint(); }, () => Choose(s));
            _slots.Add(s);
        }

        _purseIcon = MetaUi.Image("Obol", Panel, MetaUi.Sprite("obol"), new Vector2(58, 58));
        _purseIcon.rectTransform.anchoredPosition = new Vector2(-560, -305);
        _purse = MetaUi.Text("Purse", Panel, new Vector2(-400, -305), new Vector2(260, 60), 40, TextAlignmentOptions.Left);
        _purse.color = MetaUi.Gold;

        _buy = MetaUi.Button("Buy", Panel, new Vector2(230, -305), new Vector2(300, 84), "btn_seal", out _buyLabel, 32);
        _buy.onClick.AddListener(Buy);
        Button leave = MetaUi.Button("Leave", Panel, new Vector2(550, -305), new Vector2(260, 84), "btn_paper", out _leaveLabel, 32);
        _leaveLabel.color = MetaUi.InkBrown;
        leave.onClick.AddListener(Close);
    }

    private static Sprite Icon(Ware w)
    {
        switch (w)
        {
            case Ware.Draught: return MetaUi.Sprite("page_satchel");
            case Ware.Salve: return MetaUi.Sprite("page_vitality");
            case Ware.Polish: return MetaUi.Sprite("page_wellspring");
        }
        // the cache: a stat gem's own picture
        PersistentEquipment pe = PersistentEquipment.Instance;
        if (pe != null)
            foreach (GameObject p in pe.masterGemDatabase)
            {
                DraggableGem g = p != null ? p.GetComponentInChildren<DraggableGem>(true) : null;
                if (g != null && g.LinkedGemData != null && !(g.LinkedGemData is SkillGemData) && g.gemIcon != null) return g.gemIcon;
            }
        return MetaUi.Sprite("page_fortune");
    }

    // Why a ware can't be bought right now (null if it can).
    private string Blocked(Slot s)
    {
        if (_peddler != null && _peddler.IsSold(s.Ware)) return MetaUi.L("Meta_Shop_Sold");
        PlayerHealth p = FindFirstObjectByType<PlayerHealth>();
        if (s.Ware == Ware.Draught && p != null && p.CurrentPotions >= p.MaxPotions) return MetaUi.L("Meta_Shop_Full");
        if (s.Ware == Ware.Salve && p != null && p.CurrentHealth >= p.MaxHealth - 0.5f) return MetaUi.L("Meta_Shop_Full");
        return null;
    }

    private static int Purse => RunTracker.Instance != null ? RunTracker.Instance.Obols : 0;

    private void Refresh()
    {
        Title.text = MetaUi.L("Meta_Shop_Title");
        Sub.text = MetaUi.L("Meta_Shop_Sub");
        _leaveLabel.text = MetaUi.L("Meta_Shop_Leave");
        foreach (Slot s in _slots)
        {
            s.Price = Price(s.Ware);
            s.Altar.Name.text = MetaUi.L("Meta_Ware_" + s.Ware);
            s.Altar.Body.text = MetaUi.L("Meta_WareDesc_" + s.Ware);
            string blocked = Blocked(s);
            s.Altar.Foot.text = blocked ?? MetaUi.L("Meta_Shop_Price", s.Price);
            s.Altar.Foot.color = blocked != null ? Ash : Purse >= s.Price ? MetaUi.Gold : new Color(1f, 0.45f, 0.4f);
            s.Altar.Icon.color = blocked != null ? new Color(0.45f, 0.42f, 0.42f) : Color.white;
        }
        _purse.text = Purse.ToString("N0");
        Paint();
    }

    private void Choose(Slot s)
    {
        if (_selected != s) FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Click");
        _selected = s;
        Paint();
    }

    private void Paint()
    {
        foreach (Slot s in _slots) Light(s.Altar, s == _selected, s == _hovered);
        Slot shown = _hovered ?? _selected;
        if (_selected == null)
        {
            _buyLabel.text = MetaUi.L("Meta_Shop_Buy");
            _buy.interactable = false;
            Hint.text = shown != null ? MetaUi.L("Meta_WareDesc_" + shown.Ware) : MetaUi.L("Meta_Shop_Hint");
            return;
        }
        string blocked = Blocked(_selected);
        bool afford = Purse >= _selected.Price;
        _buyLabel.text = MetaUi.L("Meta_Shop_Buy");
        _buy.interactable = blocked == null && afford;
        Hint.text = blocked ?? (afford ? MetaUi.L("Meta_WareDesc_" + (shown ?? _selected).Ware) : MetaUi.L("Meta_Shop_Poor"));
    }

    protected override void OnOpened()
    {
        if (EventSystem.current != null && InputHelper.IsGamepadLastUsed()) EventSystem.current.SetSelectedGameObject(_slots[0].Altar.Plate.gameObject);
    }

    private void Buy()
    {
        Slot s = _selected;
        if (s == null || Blocked(s) != null || RunTracker.Instance == null) return;

        // The polish is paid when a gem is actually raised: off to the altar screen, which takes the money then.
        if (s.Ware == Ware.Polish)
        {
            if (Purse < s.Price) return;
            ShopInteractable peddler = _peddler;
            int price = s.Price;
            ShrineUpgradeUI.OpenForPurchase(() =>
            {
                if (RunTracker.Instance.SpendObols(price) && peddler != null) peddler.MarkSold(Ware.Polish);
            });
            return;
        }

        if (!RunTracker.Instance.SpendObols(s.Price)) { MetaSounds.Play(MetaSounds.Denied); return; }
        if (_peddler != null) _peddler.MarkSold(s.Ware);
        MetaSounds.Play(MetaSounds.Purchase);
        StartCoroutine(Splash(s.Altar.Icon.rectTransform, InkDrops.ObolColour));
        StartCoroutine(Pop(s.Altar.Plate.transform, 0.1f));

        PlayerHealth p = FindFirstObjectByType<PlayerHealth>();
        switch (s.Ware)
        {
            case Ware.Draught:
                if (p != null) p.AddPotion();
                break;
            case Ware.Salve:
                if (p != null) p.Heal(p.MaxHealth * 0.5f);
                break;
            case Ware.Cache:
                // The reward screen is its own: leave the stall for it.
                Close(handingOver: RewardMenuManager.Instance != null);
                if (RewardMenuManager.Instance != null) RewardMenuManager.Instance.OpenRewardMenu();
                return;
        }
        Refresh();
    }
}
