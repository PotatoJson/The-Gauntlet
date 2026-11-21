using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Binder's shelf of accessories: ten trinkets on a velvet board, each with its price or (once bought) its rank.
/// The chosen one is described on the right, rank by rank, with how close it is to the next rank, and can be bought
/// or worn. One is worn at a time; it goes with the knight through the hellgate.
/// </summary>
public class BinderyUI : MetaScreen
{
    private static BinderyUI _instance;

    private class Slot
    {
        public MetaCatalog.Accessory Item;
        public Image Frame, Icon, Glow;
        public TMP_Text Price;
        public Image PriceIcon;
        public RectTransform Pips;
    }

    private readonly List<Slot> _slots = new List<Slot>();
    private Slot _selected;   // chosen (clicked): what the button buys or wears
    private Slot _preview;    // under the pointer: described, not chosen
    private Slot Shown => _preview ?? _selected;
    private Image _bigIcon, _xpFill;
    private TMP_Text _name, _what, _rankLines, _xp, _buttonLabel, _held, _worn;
    private Button _action;
    private float _glowTime;

    public static void Open()
    {
        if (_instance == null) _instance = Create<BinderyUI>("[Bindery]", "bindery_board", new Vector2(1500, 900));
        _instance._preview = null;
        _instance.OpenScreen();
        MetaCatalog.Accessory worn = MetaCatalog.Worn;
        Slot first = _instance._slots[0];
        foreach (Slot s in _instance._slots) if (worn != null && s.Item == worn) first = s;
        _instance.Select(_instance._selected ?? first);
    }

    protected override void Build()
    {
        TMP_Text title = MetaUi.Text("Title", Panel, new Vector2(-132, 362), new Vector2(560, 70), 50, TextAlignmentOptions.Center);
        title.text = MetaUi.L("Meta_Bindery_Title");
        title.color = MetaUi.Gold;
        TMP_Text sub = MetaUi.Text("Sub", Panel, new Vector2(-180, 305), new Vector2(800, 40), 24, TextAlignmentOptions.Center);
        sub.text = MetaUi.L("Meta_Bindery_Sub");
        sub.color = MetaUi.Parchment;

        for (int i = 0; i < MetaCatalog.Accessories.Length; i++)
        {
            MetaCatalog.Accessory a = MetaCatalog.Accessories[i];
            int col = i % 6, row = i / 6;
            Vector2 pos = new Vector2(-620 + col * 150, 140 - row * 260);

            var s = new Slot { Item = a };
            s.Glow = MetaUi.Image("Glow", Panel, MetaUi.Sprite("worn_glow"), new Vector2(170, 170));
            s.Glow.rectTransform.anchoredPosition = pos;
            s.Glow.color = a.Tint;
            s.Frame = MetaUi.Image("Slot " + a.Id, Panel, MetaUi.Sprite("slot"), new Vector2(120, 120));
            s.Frame.rectTransform.anchoredPosition = pos;
            s.Frame.raycastTarget = true;
            Button b = s.Frame.gameObject.AddComponent<Button>();
            b.targetGraphic = s.Frame;
            // Hover previews, click chooses; buying is on the button, never by accident.
            PreviewAndChoose(s.Frame.gameObject, () => Preview(s), () => Unpreview(s), () => Select(s));
            s.Icon = MetaUi.Image("Icon", s.Frame.transform, MetaCatalog.Icon(a.Icon), new Vector2(100, 100));
            s.Icon.preserveAspect = true;

            s.PriceIcon = MetaUi.Image("Ink", Panel, MetaCatalog.Icon("ink"), new Vector2(30, 30));
            s.PriceIcon.rectTransform.anchoredPosition = pos + new Vector2(-30, -92);
            s.Price = MetaUi.Text("Price", Panel, pos + new Vector2(20, -92), new Vector2(90, 36), 28, TextAlignmentOptions.Left);
            s.Pips = MetaUi.Rect("Pips", Panel, new Vector2(120, 20));
            s.Pips.anchoredPosition = pos + new Vector2(0, -92);
            _slots.Add(s);
        }

        _worn = MetaUi.Text("Worn", Panel, new Vector2(-250, -360), new Vector2(900, 40), 26, TextAlignmentOptions.Center);
        _worn.color = MetaUi.Parchment;

        // the detail column
        _bigIcon = MetaUi.Image("Big", Panel, null, new Vector2(150, 150));
        _bigIcon.rectTransform.anchoredPosition = new Vector2(470, 260);
        _bigIcon.preserveAspect = true;
        _name = MetaUi.Text("Name", Panel, new Vector2(470, 155), new Vector2(460, 60), 40, TextAlignmentOptions.Center);
        _name.color = MetaUi.Gold;
        _what = MetaUi.Text("What", Panel, new Vector2(470, 70), new Vector2(440, 110), 24, TextAlignmentOptions.Center);
        _what.color = MetaUi.Parchment;
        _rankLines = MetaUi.Text("Ranks", Panel, new Vector2(470, -75), new Vector2(440, 160), 22, TextAlignmentOptions.TopLeft);
        _rankLines.color = MetaUi.Parchment;

        Image xpFrame = MetaUi.Image("XP", Panel, MetaUi.Sprite("xp_frame"), new Vector2(400, 26));
        xpFrame.rectTransform.anchoredPosition = new Vector2(470, -180);
        if (xpFrame.sprite == null) xpFrame.color = new Color(0.1f, 0.05f, 0.05f);
        _xpFill = MetaUi.Image("Fill", xpFrame.transform, MetaUi.Sprite("xp_fill"), new Vector2(392, 18));
        _xpFill.type = Image.Type.Filled;
        _xpFill.fillMethod = Image.FillMethod.Horizontal;
        if (_xpFill.sprite == null) _xpFill.color = InkDrops.InkColour;
        _xp = MetaUi.Text("XP text", Panel, new Vector2(470, -212), new Vector2(460, 34), 20, TextAlignmentOptions.Center);
        _xp.color = MetaUi.Parchment;

        _action = MetaUi.Button("Act", Panel, new Vector2(470, -285), new Vector2(330, 86), "btn_seal", out _buttonLabel, 32);
        _action.onClick.AddListener(Act);
        _held = MetaUi.Text("Held", Panel, new Vector2(470, -360), new Vector2(460, 34), 22, TextAlignmentOptions.Center);
        _held.color = MetaUi.Parchment;

        Button close = MetaUi.Button("Close", Panel, new Vector2(700, 400), new Vector2(64, 64), "btn_close", out TMP_Text x, 30);
        if (close.GetComponent<Image>().sprite == null) x.text = "X";
        close.onClick.AddListener(Close);
    }

    private void Preview(Slot s)
    {
        if (_preview == s) return;
        _preview = s;
        FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Hover");
        Refresh();
    }

    private void Unpreview(Slot s)
    {
        if (_preview != s) return;
        _preview = null;
        Refresh();
    }

    private void Select(Slot s)
    {
        if (_selected != s) FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Click");
        _selected = s;
        _preview = null;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != s.Frame.gameObject)
            EventSystem.current.SetSelectedGameObject(s.Frame.gameObject);
        Refresh();
    }

    private void Refresh()
    {
        MetaCatalog.Accessory worn = MetaCatalog.Worn;
        foreach (Slot s in _slots)
        {
            bool owned = MetaProgress.Owns(s.Item.Id);
            s.Frame.sprite = MetaUi.Sprite(s == _selected ? "slot_selected" : "slot") ?? s.Frame.sprite;
            s.Icon.color = owned ? Color.white : new Color(0.45f, 0.4f, 0.42f);
            s.Price.gameObject.SetActive(!owned);
            s.PriceIcon.gameObject.SetActive(!owned);
            s.Price.text = s.Item.Price.ToString();
            s.Price.color = MetaProgress.Ink >= s.Item.Price ? MetaUi.Parchment : new Color(1f, 0.45f, 0.4f);
            s.Pips.gameObject.SetActive(owned);
            if (owned) MetaUi.Pips(s.Pips, MetaProgress.AccessoryRank(s.Item.Id), MetaCatalog.MaxAccessoryRank, 18, 5);
            s.Glow.enabled = s.Item == worn;
            s.Frame.rectTransform.localScale = Vector3.one * (s == _preview && s != _selected ? 1.06f : 1f);
        }
        _worn.text = worn != null ? MetaUi.L("Meta_Bindery_Wearing", MetaUi.L("Meta_" + worn.Id + "_Name")) : MetaUi.L("Meta_Bindery_WearingNone");

        MetaCatalog.Accessory a = Shown.Item;
        bool previewing = Shown != _selected;
        bool has = MetaProgress.Owns(a.Id);
        int rank = MetaProgress.AccessoryRank(a.Id);
        _bigIcon.sprite = MetaCatalog.Icon(a.Icon);
        _bigIcon.color = has ? Color.white : new Color(0.6f, 0.55f, 0.55f);
        _name.text = MetaUi.L("Meta_" + a.Id + "_Name");
        _what.text = MetaUi.L("Meta_" + a.Id + "_Desc");

        string lines = "";
        for (int r = 1; r <= MetaCatalog.MaxAccessoryRank; r++)
        {
            string line = MetaUi.L(RankKey(a, r), Target(a));
            bool on = has && r <= rank;
            lines += (on ? "<color=#ffd27a>" : "<color=#9a8a80>") + Roman(r) + "  " + line + "</color>\n";
        }
        _rankLines.text = lines;

        int xp = MetaProgress.AccessoryXp(a.Id);
        if (rank >= MetaCatalog.MaxAccessoryRank)
        {
            _xpFill.fillAmount = 1f;
            _xp.text = MetaUi.L("Meta_Bindery_RankMax");
        }
        else
        {
            int from = MetaCatalog.RankXp[rank - 1], to = MetaCatalog.RankXp[rank];
            _xpFill.fillAmount = has ? Mathf.Clamp01((xp - from) / (float)(to - from)) : 0f;
            _xp.text = has ? MetaUi.L("Meta_Bindery_XP", xp, to) : MetaUi.L("Meta_Bindery_XPHint");
        }

        if (previewing)
        {
            _buttonLabel.text = MetaUi.L("Meta_Hint_ClickToChoose");
            _action.interactable = false;
        }
        else if (!has)
        {
            _buttonLabel.text = MetaUi.L("Meta_Bindery_Buy", a.Price);
            _action.interactable = MetaProgress.Ink >= a.Price;
        }
        else if (worn == a)
        {
            _buttonLabel.text = MetaUi.L("Meta_Bindery_TakeOff");
            _action.interactable = true;
        }
        else
        {
            _buttonLabel.text = MetaUi.L("Meta_Bindery_Wear");
            _action.interactable = true;
        }
        _held.text = MetaUi.L("Meta_Held", MetaProgress.Ink);
    }

    private static string RankKey(MetaCatalog.Accessory a, int r) => a.Effect switch
    {
        MetaCatalog.AccessoryEffect.SkillGem => "Meta_RankGem_" + r,
        MetaCatalog.AccessoryEffect.Element => "Meta_RankElement_" + r,
        MetaCatalog.AccessoryEffect.Gamble => "Meta_RankDie_" + r,
        MetaCatalog.AccessoryEffect.StartingObols => "Meta_RankPurse_" + r,
        _ => "Meta_RankBookmark_" + r,
    };

    private static string Target(MetaCatalog.Accessory a) => a.Effect switch
    {
        MetaCatalog.AccessoryEffect.SkillGem => MetaUi.L("Meta_Gem_" + a.Target),
        MetaCatalog.AccessoryEffect.Element => MetaUi.L("Meta_Element_" + a.Target),
        _ => "",
    };

    public static string Roman(int r) => r switch { 1 => "I", 2 => "II", 3 => "III", _ => r.ToString() };

    private void Act()
    {
        if (Shown != _selected) return;
        MetaCatalog.Accessory a = _selected.Item;
        if (!MetaProgress.Owns(a.Id))
        {
            if (!MetaProgress.Buy(a)) { MetaSounds.Play(MetaSounds.Denied); return; }
            MetaSounds.Play(MetaSounds.Purchase);
            StartCoroutine(Splash(_selected.Frame.rectTransform, a.Tint));
            StartCoroutine(Pop(_bigIcon.transform, 0.35f));
        }
        else
        {
            MetaProgress.Equip(MetaCatalog.Worn == a ? "" : a.Id);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gems/Gauntlet_Swap");
            StartCoroutine(Pop(_selected.Frame.transform, 0.2f));
        }
        Refresh();
        LobbyShelf.RefreshAll();
    }

    protected override void Update()
    {
        base.Update();
        if (Current != this) return;
        _glowTime += Time.unscaledDeltaTime;
        foreach (Slot s in _slots)
        {
            if (s.Glow.enabled) s.Glow.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(_glowTime * 3f));
        }
        if (EventSystem.current != null)
        {
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            foreach (Slot s in _slots) if (sel == s.Frame.gameObject && s != _selected) { Select(s); break; }
        }
    }
}
