using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Scribe's Codex: an open book. The left page lists the pages that can be inscribed (permanent upgrades),
/// each with its rank; the right page shows the chosen one, what it does now and at the next rank, and its price in
/// Soul Ink. Inscribing spends the ink, splashes, and fills the next rank.
/// </summary>
public class CodexUI : MetaScreen
{
    private static CodexUI _instance;

    private class Entry
    {
        public MetaCatalog.Page Page;
        public Button Button;
        public Image Frame, Icon;
        public RectTransform Pips;
    }

    private readonly List<Entry> _entries = new List<Entry>();
    private Entry _selected;   // chosen (clicked): what Inscribe acts on
    private Entry _preview;    // under the pointer: shown on the right page, but not chosen
    private Entry Shown => _preview ?? _selected;
    private Image _bigIcon;
    private TMP_Text _name, _desc, _now, _rank, _cost, _held, _buttonLabel, _hint;
    private RectTransform _bigPips;
    private Button _inscribe;

    protected override string CoverSprite => "codex_cover";

    public static void Open()
    {
        if (_instance == null) _instance = Create<CodexUI>("[Codex]", "book_spread", new Vector2(1440, 900));
        _instance._preview = null;
        _instance.OpenScreen();
        _instance.Select(_instance._selected ?? _instance._entries[0]);
    }

    protected override void Build()
    {
        // left page: the contents
        MetaUi.Text("Title", Panel, new Vector2(-360, 330), new Vector2(520, 70), 52, TextAlignmentOptions.Center).text = MetaUi.L("Meta_Codex_Title");
        MetaUi.Text("Sub", Panel, new Vector2(-360, 278), new Vector2(520, 40), 24, TextAlignmentOptions.Center).text = MetaUi.L("Meta_Codex_Sub");
        TMP_Text sub = Panel.Find("Sub").GetComponent<TMP_Text>();
        sub.color = MetaUi.Faded;

        for (int i = 0; i < MetaCatalog.Pages.Length; i++)
        {
            MetaCatalog.Page page = MetaCatalog.Pages[i];
            int col = i % 2, row = i / 2;
            int rows = (MetaCatalog.Pages.Length + 1) / 2;
            Vector2 pos = new Vector2(-490 + col * 260, rows > 4 ? 190 - row * 122 : 160 - row * 150);

            var e = new Entry { Page = page };
            e.Frame = MetaUi.Image("Slot " + page.Id, Panel, MetaUi.Sprite("slot"), new Vector2(104, 104));
            e.Frame.rectTransform.anchoredPosition = pos;
            e.Frame.raycastTarget = true;
            e.Button = e.Frame.gameObject.AddComponent<Button>();
            e.Button.targetGraphic = e.Frame;
            PreviewAndChoose(e.Frame.gameObject, () => Preview(e), () => Unpreview(e), () => Select(e));

            e.Icon = MetaUi.Image("Icon", e.Frame.transform, MetaCatalog.Icon("page_" + page.Id), new Vector2(80, 80));
            e.Icon.preserveAspect = true;

            TMP_Text label = MetaUi.Text("Name", Panel, pos + new Vector2(140, 18), new Vector2(160, 60), 22, TextAlignmentOptions.Left);
            label.text = MetaUi.L("Meta_" + page.Id + "_Name");
            e.Pips = MetaUi.Rect("Pips", Panel, new Vector2(140, 20));
            e.Pips.anchoredPosition = pos + new Vector2(130, -24);
            _entries.Add(e);
        }

        // right page: the chosen page
        _bigIcon = MetaUi.Image("Big Icon", Panel, null, new Vector2(150, 150));
        _bigIcon.rectTransform.anchoredPosition = new Vector2(360, 240);
        _bigIcon.preserveAspect = true;
        _name = MetaUi.Text("Name", Panel, new Vector2(360, 130), new Vector2(560, 60), 44, TextAlignmentOptions.Center);
        _name.color = MetaUi.Blood;
        _bigPips = MetaUi.Rect("Pips", Panel, new Vector2(300, 30));
        _bigPips.anchoredPosition = new Vector2(360, 85);
        _rank = MetaUi.Text("Rank", Panel, new Vector2(360, 55), new Vector2(560, 34), 22, TextAlignmentOptions.Center);
        _rank.color = MetaUi.Faded;
        _desc = MetaUi.Text("Desc", Panel, new Vector2(360, -20), new Vector2(540, 120), 26, TextAlignmentOptions.Center);
        _now = MetaUi.Text("Now", Panel, new Vector2(360, -120), new Vector2(560, 70), 26, TextAlignmentOptions.Center);
        _now.color = MetaUi.Blood;

        Image inkIcon = MetaUi.Image("Ink", Panel, MetaCatalog.Icon("ink"), new Vector2(44, 44));
        inkIcon.rectTransform.anchoredPosition = new Vector2(290, -190);
        _cost = MetaUi.Text("Cost", Panel, new Vector2(415, -190), new Vector2(180, 50), 36, TextAlignmentOptions.Left);

        _inscribe = MetaUi.Button("Inscribe", Panel, new Vector2(360, -275), new Vector2(330, 86), "btn_seal", out _buttonLabel, 32);
        _inscribe.onClick.AddListener(Inscribe);

        _held = MetaUi.Text("Held", Panel, new Vector2(360, -355), new Vector2(560, 34), 22, TextAlignmentOptions.Center);
        _held.color = MetaUi.Faded;
        _hint = MetaUi.Text("Hint", Panel, new Vector2(-360, -362), new Vector2(560, 30), 20, TextAlignmentOptions.Center);
        _hint.color = MetaUi.Faded;
        _hint.text = MetaUi.L("Meta_Hint_Choose");

        Button close = MetaUi.Button("Close", Panel, new Vector2(660, 400), new Vector2(64, 64), "btn_close", out TMP_Text x, 30);
        if (close.GetComponent<Image>().sprite == null) x.text = "X";
        close.onClick.AddListener(Close);
    }

    // Hovering shows a page without choosing it, so sliding the pointer over the others on the way to the button
    // doesn't change what gets inscribed. Clicking (or moving the pad's selection) chooses.
    private void Preview(Entry e)
    {
        if (_preview == e) return;
        _preview = e;
        FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Hover");
        Refresh();
    }

    private void Unpreview(Entry e)
    {
        if (_preview != e) return;
        _preview = null;
        Refresh();
    }

    private void Select(Entry e)
    {
        bool changed = _selected != e;
        _selected = e;
        _preview = null;
        if (changed) FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Click");
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != e.Frame.gameObject)
            EventSystem.current.SetSelectedGameObject(e.Frame.gameObject);
        Refresh();
    }

    private void Refresh()
    {
        foreach (Entry e in _entries)
        {
            int r = MetaProgress.Rank(e.Page.Id);
            MetaUi.Pips(e.Pips, r, e.Page.MaxRank, 16, 4);
            e.Frame.sprite = MetaUi.Sprite(e == _selected ? "slot_selected" : "slot") ?? e.Frame.sprite;
            e.Icon.color = r > 0 || e == Shown ? Color.white : new Color(0.75f, 0.7f, 0.65f);
            e.Frame.rectTransform.localScale = Vector3.one * (e == _preview && e != _selected ? 1.06f : 1f);
        }

        MetaCatalog.Page p = Shown.Page;
        bool previewing = Shown != _selected;
        int rank = MetaProgress.Rank(p.Id);
        bool maxed = rank >= p.MaxRank;
        int cost = p.Cost(rank);

        _bigIcon.sprite = MetaCatalog.Icon("page_" + p.Id);
        _name.text = MetaUi.L("Meta_" + p.Id + "_Name");
        _desc.text = MetaUi.L("Meta_" + p.Id + "_Desc");
        MetaUi.Pips(_bigPips, rank, p.MaxRank, 26, 8);
        _rank.text = MetaUi.L("Meta_Rank", rank, p.MaxRank);
        _now.text = maxed
            ? MetaUi.L("Meta_Codex_Maxed", Effect(p, rank))
            : MetaUi.L("Meta_Codex_NowNext", Effect(p, rank), Effect(p, rank + 1));
        _cost.text = maxed ? "—" : cost.ToString();
        _cost.color = maxed || MetaProgress.Ink >= cost ? MetaUi.InkBrown : MetaUi.Blood;
        _buttonLabel.text = MetaUi.L(previewing ? "Meta_Hint_ClickToChoose" : maxed ? "Meta_Codex_Complete" : "Meta_Codex_Inscribe");
        _inscribe.interactable = !previewing && !maxed && MetaProgress.Ink >= cost;
        _held.text = MetaUi.L("Meta_Held", MetaProgress.Ink);
    }

    /// <summary>What a page gives at a rank, in words ("+30 max health").</summary>
    public static string Effect(MetaCatalog.Page p, int rank)
    {
        float v = p.PerRank * rank;
        string n = p.Effect == MetaCatalog.PageEffect.Damage || p.Effect == MetaCatalog.PageEffect.InkGain || p.Effect == MetaCatalog.PageEffect.Fortune
            ? Mathf.RoundToInt(v * 100f).ToString()
            : Mathf.RoundToInt(v).ToString();
        return MetaUi.L("Meta_Fx_" + p.Effect, n);
    }

    private void Inscribe()
    {
        if (_selected == null || Shown != _selected) return;
        if (!MetaProgress.Inscribe(_selected.Page))
        {
            MetaSounds.Play(MetaSounds.Denied);
            return;
        }
        MetaSounds.Play(MetaSounds.Inscribe);
        SteamAchievements.Unlock(SteamAchievements.Inscribed);
        StartCoroutine(Splash(_bigIcon.rectTransform, InkDrops.InkColour));
        StartCoroutine(Pop(_bigIcon.transform, 0.35f));
        StartCoroutine(Pop(_selected.Frame.transform, 0.2f));
        Refresh();
    }

    protected override void Update()
    {
        base.Update();
        if (Current == this && _selected != null && EventSystem.current != null)
        {
            // Keyboard / pad: moving the selection moves the page shown.
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            foreach (Entry e in _entries) if (sel == e.Frame.gameObject && e != _selected) { Select(e); break; }
        }
    }
}
