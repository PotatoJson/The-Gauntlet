using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// At the hellgate: "Descend?" with what goes down with the knight (the worn accessory and its rank, the Codex pages
/// inscribed). Descend starts the run; Not yet closes.
/// </summary>
public class DescendUI : MetaScreen
{
    private static DescendUI _instance;
    private static System.Action _descend;

    private TMP_Text _acc, _pages;
    private Image _accIcon;
    private RectTransform _accPips;

    public static void Open(System.Action descend)
    {
        _descend = descend;
        if (_instance == null) _instance = Create<DescendUI>("[Descend]", "gate_card", new Vector2(760, 560));
        _instance.OpenScreen();
        _instance.Refresh();
    }

    protected override void Build()
    {
        Image card = Backdrop;
        if (card.sprite != null) card.type = Image.Type.Tiled; // the obsidian grain repeats instead of smearing
        TMP_Text title = MetaUi.Text("Title", Panel, new Vector2(0, 200), new Vector2(640, 70), 52, TextAlignmentOptions.Center);
        title.text = MetaUi.L("Meta_Gate_Title");
        title.color = MetaUi.Gold;
        TMP_Text sub = MetaUi.Text("Sub", Panel, new Vector2(0, 145), new Vector2(620, 40), 24, TextAlignmentOptions.Center);
        sub.text = MetaUi.L("Meta_Gate_Sub");
        sub.color = MetaUi.Parchment;

        _accIcon = MetaUi.Image("Acc", Panel, null, new Vector2(96, 96));
        _accIcon.rectTransform.anchoredPosition = new Vector2(-220, 40);
        _accIcon.preserveAspect = true;
        _acc = MetaUi.Text("AccName", Panel, new Vector2(50, 55), new Vector2(460, 60), 30, TextAlignmentOptions.Left);
        _acc.color = MetaUi.Parchment;
        _accPips = MetaUi.Rect("Pips", Panel, new Vector2(120, 20));
        _accPips.anchoredPosition = new Vector2(-150, 5);
        _pages = MetaUi.Text("Pages", Panel, new Vector2(0, -60), new Vector2(620, 40), 26, TextAlignmentOptions.Center);
        _pages.color = MetaUi.Parchment;

        Button go = MetaUi.Button("Descend", Panel, new Vector2(-150, -180), new Vector2(270, 84), "btn_seal", out TMP_Text goLabel, 32);
        goLabel.text = MetaUi.L("Meta_Gate_Go");
        go.onClick.AddListener(() => { Close(); _descend?.Invoke(); });
        Button stay = MetaUi.Button("Stay", Panel, new Vector2(150, -180), new Vector2(270, 84), "btn_paper", out TMP_Text stayLabel, 30);
        stayLabel.text = MetaUi.L("Meta_Gate_Stay");
        stayLabel.color = MetaUi.InkBrown;
        stay.onClick.AddListener(Close);
    }

    private void Refresh()
    {
        MetaCatalog.Accessory a = MetaCatalog.Worn;
        _accIcon.enabled = a != null;
        _accPips.gameObject.SetActive(a != null);
        _acc.alignment = a != null ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        _acc.rectTransform.anchoredPosition = a != null ? new Vector2(50, 55) : new Vector2(0, 40);
        if (a != null)
        {
            _accIcon.sprite = MetaCatalog.Icon(a.Icon);
            _acc.text = MetaUi.L("Meta_" + a.Id + "_Name");
            MetaUi.Pips(_accPips, MetaProgress.AccessoryRank(a.Id), MetaCatalog.MaxAccessoryRank, 18, 5);
        }
        else _acc.text = MetaUi.L("Meta_Gate_NoAcc");

        int ranks = 0, max = 0;
        foreach (MetaCatalog.Page p in MetaCatalog.Pages) { ranks += MetaProgress.Rank(p.Id); max += p.MaxRank; }
        _pages.text = MetaUi.L("Meta_Gate_Pages", ranks, max);
    }
}
