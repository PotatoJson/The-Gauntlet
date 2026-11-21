using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Chapter closed": the page the Library opens on after a run. How deep the knight got, what he cleared and slew,
/// the Soul Ink he carried back (counted up), and what his accessory learned (a rank-up gets its own flourish). Lifetime
/// numbers along the bottom.
/// </summary>
public class RunSummaryUI : MetaScreen
{
    private static RunSummaryUI _instance;

    private TMP_Text _title, _depth, _stats, _ink, _accessory, _lifetime;
    private Image _accIcon, _inkIcon;
    private Button _continue;
    private MetaProgress.RunSummary _run;

    public static void Open(MetaProgress.RunSummary run)
    {
        if (_instance == null) _instance = Create<RunSummaryUI>("[RunSummary]", "summary_page", new Vector2(820, 940));
        _instance._run = run;
        _instance.OpenScreen();
        _instance.StartCoroutine(_instance.Play());
    }

    protected override void Build()
    {
        _title = MetaUi.Text("Title", Panel, new Vector2(0, 360), new Vector2(680, 80), 54, TextAlignmentOptions.Center);
        _title.color = MetaUi.Blood;
        _depth = MetaUi.Text("Depth", Panel, new Vector2(0, 290), new Vector2(680, 50), 28, TextAlignmentOptions.Center);
        _depth.color = MetaUi.Faded;
        _stats = MetaUi.Text("Stats", Panel, new Vector2(0, 130), new Vector2(560, 220), 30, TextAlignmentOptions.Center);
        _stats.lineSpacing = 18f;

        _inkIcon = MetaUi.Image("Ink", Panel, MetaCatalog.Icon("ink"), new Vector2(64, 64));
        _inkIcon.rectTransform.anchoredPosition = new Vector2(-120, -40);
        _ink = MetaUi.Text("Ink", Panel, new Vector2(75, -40), new Vector2(300, 70), 52, TextAlignmentOptions.Left);
        _ink.color = new Color(0.45f, 0.12f, 0.6f);

        _accIcon = MetaUi.Image("Acc", Panel, null, new Vector2(80, 80));
        _accIcon.rectTransform.anchoredPosition = new Vector2(-230, -160);
        _accIcon.preserveAspect = true;
        _accessory = MetaUi.Text("Accessory", Panel, new Vector2(40, -160), new Vector2(460, 90), 26, TextAlignmentOptions.Left);

        _lifetime = MetaUi.Text("Lifetime", Panel, new Vector2(0, -260), new Vector2(680, 40), 22, TextAlignmentOptions.Center);
        _lifetime.color = MetaUi.Faded;

        _continue = MetaUi.Button("Continue", Panel, new Vector2(0, -350), new Vector2(330, 86), "btn_seal", out TMP_Text label, 32);
        label.text = MetaUi.L("Meta_Summary_Continue");
        _continue.onClick.AddListener(Close);
    }

    protected override void OnClosed() => MetaProgress.MarkRunSeen();

    private IEnumerator Play()
    {
        MetaProgress.RunSummary r = _run;
        _title.text = MetaUi.L(r.won ? "Meta_Summary_Won" : "Meta_Summary_Lost");
        _depth.text = MetaUi.L("Meta_Summary_Depth", MetaUi.L("Meta_Depth_" + Mathf.Clamp(r.depth, 1, 3)));
        int minutes = Mathf.FloorToInt(r.seconds / 60f), secs = Mathf.FloorToInt(r.seconds % 60f);
        _stats.text = MetaUi.L("Meta_Summary_Stats", r.rooms, r.kills, r.bosses, $"{minutes}:{secs:00}");
        _lifetime.text = MetaUi.L("Meta_Summary_Lifetime", MetaProgress.Runs, MetaProgress.Deaths, MetaProgress.Wins);

        MetaCatalog.Accessory a = MetaCatalog.FindAccessory(r.accessory);
        _accIcon.enabled = a != null;
        if (a != null)
        {
            _accIcon.sprite = MetaCatalog.Icon(a.Icon);
            string name = MetaUi.L("Meta_" + a.Id + "_Name");
            _accessory.text = r.accessoryRankAfter > r.accessoryRankBefore
                ? MetaUi.L("Meta_Summary_RankUp", name, BinderyUI.Roman(r.accessoryRankAfter))
                : MetaUi.L("Meta_Summary_AccXp", name, r.accessoryXp);
        }
        else _accessory.text = MetaUi.L("Meta_Summary_NoAcc");

        // The ink, counted up.
        _ink.text = "0";
        yield return new WaitForSecondsRealtime(0.45f);
        float shown = 0f;
        while (shown < r.inkEarned)
        {
            shown = Mathf.MoveTowards(shown, r.inkEarned, Mathf.Max(30f, r.inkEarned * 1.4f) * Time.unscaledDeltaTime);
            _ink.text = "+" + Mathf.RoundToInt(shown);
            _inkIcon.rectTransform.localScale = Vector3.one * (1f + 0.15f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 18f)));
            yield return null;
        }
        _inkIcon.rectTransform.localScale = Vector3.one;
        MetaSounds.Play(MetaSounds.Ink);
        StartCoroutine(Pop(_ink.transform, 0.3f));

        if (a != null && r.accessoryRankAfter > r.accessoryRankBefore)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            MetaSounds.Play(MetaSounds.Banner);
            StartCoroutine(Splash(_accIcon.rectTransform, a.Tint));
            yield return Pop(_accIcon.transform, 0.5f);
        }
    }
}
