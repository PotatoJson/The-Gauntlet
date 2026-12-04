using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The Compendium: a book of everything the knight has met, in three tabs: gems, gauntlets, and a bestiary of foes
/// with how many he has slain. An entry fills in the first time it's seen (a gem offered or picked up, a gauntlet in a
/// chest or on a hand, a foe that spots him); until then it's a black shape with a question mark. Entries seen since
/// the book was last read are marked NEW. Hover to read an entry, click to keep it on the right-hand page.
/// </summary>
public class CompendiumUI : MetaScreen
{
    private static CompendiumUI _instance;

    private const int Columns = 4;
    private const float Cell = 118f;

    private class Item
    {
        public MetaProgress.Kind Kind;
        public string Id;
        public Sprite Icon;
        public string Name, Desc, Type, Extra;
    }

    private class Tile
    {
        public Item Item;
        public Image Frame, Icon;
        public TMP_Text Mark, New;
    }

    private MetaProgress.Kind _tab = MetaProgress.Kind.Gem;
    private readonly List<Tile> _tiles = new List<Tile>();
    private Tile _chosen, _preview;
    private Tile Shown => _preview ?? _chosen;

    private RectTransform _grid;
    private readonly Dictionary<MetaProgress.Kind, (Image img, TMP_Text label)> _tabs = new Dictionary<MetaProgress.Kind, (Image, TMP_Text)>();
    private TMP_Text _found, _name, _type, _desc, _extra, _bigMark, _newTag;
    private Image _big;

    protected override string CoverSprite => "compendium_cover";

    public static void Open()
    {
        if (_instance == null) _instance = Create<CompendiumUI>("[Compendium]", "book_spread", new Vector2(1440, 900));
        _instance.OpenScreen();
        _instance.ShowTab(_instance._tab);
    }

    protected override void Build()
    {
        TMP_Text title = MetaUi.Text("Title", Panel, new Vector2(-360, 330), new Vector2(520, 70), 50, TextAlignmentOptions.Center);
        title.text = MetaUi.L("Meta_Comp_Title");
        TMP_Text sub = MetaUi.Text("Sub", Panel, new Vector2(-360, 280), new Vector2(560, 36), 22, TextAlignmentOptions.Center);
        sub.text = MetaUi.L("Meta_Comp_Sub");
        sub.color = MetaUi.Faded;

        MetaProgress.Kind[] kinds = { MetaProgress.Kind.Gem, MetaProgress.Kind.Gauntlet, MetaProgress.Kind.Foe };
        for (int i = 0; i < kinds.Length; i++)
        {
            MetaProgress.Kind k = kinds[i];
            Button b = MetaUi.Button("Tab " + k, Panel, new Vector2(-530 + i * 170, 228), new Vector2(160, 50), "btn_paper", out TMP_Text label, 22);
            b.onClick.AddListener(() => { MetaSounds.Play(MetaSounds.PageTurn); ShowTab(k); });
            _tabs[k] = (b.GetComponent<Image>(), label);
        }

        _grid = MetaUi.Rect("Grid", Panel, new Vector2(Columns * Cell, 4 * Cell));
        _grid.anchoredPosition = new Vector2(-360, -42);

        _found = MetaUi.Text("Found", Panel, new Vector2(-360, -358), new Vector2(520, 32), 22, TextAlignmentOptions.Center);
        _found.color = MetaUi.Faded;

        // the right page: the entry framed like its tile, so an unseen one's "?" has something dark to sit on
        Image plate = MetaUi.Image("Plate", Panel, MetaUi.Sprite("slot"), new Vector2(228, 228));
        plate.rectTransform.anchoredPosition = new Vector2(360, 205);
        _big = MetaUi.Image("Big", Panel, null, new Vector2(196, 196));
        _big.rectTransform.anchoredPosition = new Vector2(360, 205);
        _big.preserveAspect = true;
        _bigMark = MetaUi.Text("?", _big.transform, Vector2.zero, new Vector2(196, 196), 120, TextAlignmentOptions.Center);
        _bigMark.color = new Color(0.85f, 0.75f, 0.6f);
        _bigMark.text = "?";
        _newTag = MetaUi.Text("New", Panel, new Vector2(550, 300), new Vector2(120, 34), 24, TextAlignmentOptions.Center);
        _newTag.color = MetaUi.Blood;
        _newTag.text = MetaUi.L("Meta_Comp_New");
        _name = MetaUi.Text("Name", Panel, new Vector2(360, 55), new Vector2(560, 56), 40, TextAlignmentOptions.Center);
        _name.color = MetaUi.Blood;
        _type = MetaUi.Text("Type", Panel, new Vector2(360, 15), new Vector2(560, 30), 22, TextAlignmentOptions.Center);
        _type.color = MetaUi.Faded;
        _desc = MetaUi.Text("Desc", Panel, new Vector2(360, -95), new Vector2(520, 170), 25, TextAlignmentOptions.Top);
        _extra = MetaUi.Text("Extra", Panel, new Vector2(360, -250), new Vector2(520, 40), 28, TextAlignmentOptions.Center);
        _extra.color = MetaUi.Blood;

        Button close = MetaUi.Button("Close", Panel, new Vector2(660, 400), new Vector2(64, 64), "btn_close", out TMP_Text x, 30);
        if (close.GetComponent<Image>().sprite == null) x.text = "X";
        close.onClick.AddListener(Close);
    }

    // ---------------- what's in the book
    private static List<Item> Items(MetaProgress.Kind kind)
    {
        var list = new List<Item>();
        PersistentEquipment pe = PersistentEquipment.Instance;
        if (kind == MetaProgress.Kind.Gem && pe != null)
        {
            var ids = new HashSet<string>();
            foreach (GameObject p in pe.masterGemDatabase)
            {
                DraggableGem g = p != null ? p.GetComponentInChildren<DraggableGem>(true) : null;
                if (g == null || g.LinkedGemData == null || !ids.Add(g.LinkedGemData.name)) continue;
                Image img = p.GetComponentInChildren<Image>(true);
                list.Add(new Item
                {
                    Kind = kind, Id = g.LinkedGemData.name,
                    Icon = g.LinkedGemData.Icon != null ? g.LinkedGemData.Icon : img != null ? img.sprite : null,
                    Name = Safe(() => g.gemName.GetLocalizedString(), g.LinkedGemData.Name),
                    Desc = Safe(() => g.gemDescription.GetLocalizedString(), g.LinkedGemData.Description),
                    Type = MetaUi.L(g.LinkedGemData is SkillGemData ? "Meta_Comp_SkillGem" : "Meta_Comp_StatGem"),
                });
            }
            // skill gems first, the way the reward chest thinks of them
            list.Sort((a, b) => (a.Type == b.Type ? 0 : a.Type == MetaUi.L("Meta_Comp_SkillGem") ? -1 : 1));
        }
        else if (kind == MetaProgress.Kind.Gauntlet && pe != null)
        {
            var ids = new HashSet<string>();
            foreach (GameObject p in pe.masterGauntletDatabase)
            {
                GauntletManager m = p != null ? p.GetComponentInChildren<GauntletManager>(true) : null;
                GauntletData d = m != null ? m.LinkedGauntletData : null;
                if (d == null || d.Retired || !ids.Add(d.name)) continue;
                Image img = p.GetComponent<Image>() ?? p.GetComponentInChildren<Image>(true);
                list.Add(new Item
                {
                    Kind = kind, Id = d.name,
                    Icon = d.Icon != null ? d.Icon : img != null ? img.sprite : null,
                    Name = MetaUi.L("Meta_Gauntlet_" + d.Key),
                    Desc = MetaUi.L("Meta_GauntletDesc_" + d.Key),
                    Type = MetaUi.L("Meta_Element_" + (d.Element == ElementType.Physical ? "Physical" : d.Element.ToString())),
                    Extra = MetaUi.L("Meta_Comp_Damage", d.Damage),
                });
            }
        }
        else if (kind == MetaProgress.Kind.Foe)
        {
            foreach (var (id, boss) in MetaCatalog.Foes)
            {
                list.Add(new Item
                {
                    Kind = kind, Id = id,
                    Icon = MetaUi.Sprite("foe_" + id),
                    Name = MetaUi.L("Meta_Foe_" + id),
                    Desc = MetaUi.L("Meta_FoeDesc_" + id),
                    Type = MetaUi.L(boss ? "Meta_Comp_Boss" : "Meta_Comp_Foe"),
                    Extra = MetaUi.L("Meta_Comp_Slain", MetaProgress.Kills(id)),
                });
            }
        }
        return list;
    }

    private static string Safe(System.Func<string> get, string fallback)
    {
        try { string s = get(); return string.IsNullOrEmpty(s) ? fallback : s; }
        catch { return fallback; }
    }

    // ---------------- the tabs and the grid
    private void ShowTab(MetaProgress.Kind kind)
    {
        _tab = kind;
        _chosen = _preview = null;
        foreach (Transform t in _grid) Destroy(t.gameObject);
        _tiles.Clear();

        List<Item> items = Items(kind);
        int seen = 0;
        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            bool known = MetaProgress.HasSeen(kind, it.Id);
            if (known) seen++;
            int col = i % Columns, row = i / Columns;
            var tile = new Tile { Item = it };
            tile.Frame = MetaUi.Image("Tile " + it.Id, _grid, MetaUi.Sprite("slot"), new Vector2(100, 100));
            tile.Frame.rectTransform.anchoredPosition = new Vector2((col - (Columns - 1) * 0.5f) * Cell, (1.5f - row) * Cell);
            tile.Frame.raycastTarget = true;
            var button = tile.Frame.gameObject.AddComponent<Button>();
            button.targetGraphic = tile.Frame;
            tile.Icon = MetaUi.Image("Icon", tile.Frame.transform, it.Icon, new Vector2(78, 78));
            tile.Icon.preserveAspect = true;
            tile.Icon.color = known ? Color.white : Color.black; // unseen: a black shape...
            tile.Mark = MetaUi.Text("?", tile.Frame.transform, Vector2.zero, new Vector2(90, 90), 54, TextAlignmentOptions.Center);
            tile.Mark.color = new Color(0.85f, 0.75f, 0.6f);
            tile.Mark.text = known ? "" : "?";                    // ...with a question mark
            tile.New = MetaUi.Text("New", tile.Frame.transform, new Vector2(30, 40), new Vector2(70, 24), 16, TextAlignmentOptions.Center);
            tile.New.color = MetaUi.Blood;
            tile.New.text = known && MetaProgress.IsFresh(kind, it.Id) ? MetaUi.L("Meta_Comp_New") : "";
            Tile captured = tile;
            PreviewAndChoose(tile.Frame.gameObject, () => Preview(captured), () => Unpreview(captured), () => Choose(captured));
            _tiles.Add(tile);
        }
        _found.text = MetaUi.L("Meta_Comp_Found", seen, items.Count);

        foreach (var pair in _tabs)
        {
            bool on = pair.Key == kind;
            pair.Value.img.sprite = MetaUi.Sprite(on ? "btn_seal" : "btn_paper") ?? pair.Value.img.sprite;
            int fresh = MetaProgress.FreshCount(pair.Key);
            pair.Value.label.text = MetaUi.L("Meta_Comp_Tab_" + pair.Key) + (fresh > 0 && !on ? " •" : "");
            pair.Value.label.color = on ? MetaUi.Parchment : MetaUi.InkBrown;
        }

        if (_tiles.Count > 0) Choose(_tiles[0]);
        else ShowEntry(null);
    }

    private void Preview(Tile t)
    {
        if (_preview == t) return;
        _preview = t;
        FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Hover");
        ShowEntry(Shown);
    }

    private void Unpreview(Tile t)
    {
        if (_preview != t) return;
        _preview = null;
        ShowEntry(Shown);
    }

    private void Choose(Tile t)
    {
        _chosen = t;
        _preview = null;
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != t.Frame.gameObject)
            EventSystem.current.SetSelectedGameObject(t.Frame.gameObject);
        ShowEntry(t);
    }

    private void ShowEntry(Tile t)
    {
        foreach (Tile x in _tiles)
        {
            x.Frame.sprite = MetaUi.Sprite(x == _chosen ? "slot_selected" : "slot") ?? x.Frame.sprite;
            x.Frame.rectTransform.localScale = Vector3.one * (x == _preview && x != _chosen ? 1.06f : 1f);
        }
        if (t == null)
        {
            _big.enabled = false;
            _bigMark.text = _name.text = _type.text = _desc.text = _extra.text = _newTag.text = "";
            return;
        }

        Item it = t.Item;
        bool known = MetaProgress.HasSeen(it.Kind, it.Id);
        _big.enabled = it.Icon != null || !known;
        _big.sprite = it.Icon;
        _big.color = known ? Color.white : Color.black;
        _bigMark.text = known ? "" : "?";
        _name.text = known ? it.Name : MetaUi.L("Meta_Comp_Unknown");
        _type.text = known ? it.Type : "";
        _desc.text = known ? it.Desc : MetaUi.L("Meta_Comp_UnknownDesc");
        _extra.text = known ? it.Extra ?? "" : "";
        _newTag.text = known && MetaProgress.IsFresh(it.Kind, it.Id) ? MetaUi.L("Meta_Comp_New") : "";

        // Read now: no longer new (the tile's tag goes when it's looked at).
        if (known && MetaProgress.IsFresh(it.Kind, it.Id))
        {
            MetaProgress.MarkRead(it.Kind, it.Id);
            t.New.text = "";
        }
    }

    protected override void OnClosed() => MetaProgress.Save();

    protected override void Update()
    {
        base.Update();
        if (Current != this || EventSystem.current == null) return;
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        foreach (Tile t in _tiles) if (sel == t.Frame.gameObject && t != _chosen) { Choose(t); break; }
    }
}
