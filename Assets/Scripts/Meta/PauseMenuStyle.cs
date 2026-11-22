using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The pause menu's look, in the manner of a certain stylish JRPG but in Hell's colours: the frozen game washed red
/// under a halftone, a black band slashed across it, the choices stacked down a diagonal on torn slabs, the chosen one
/// with a red claw-slash behind it and its letters jumping, a flame beside it, the knight cut in on the right, and the
/// run at a glance in the corner. Built by Tools > Lobby > Build Pause Menu; <see cref="GauntletMenu"/> still does the
/// pausing, the input and what each choice does, and calls <see cref="Open"/> and <see cref="Close"/>.
/// </summary>
public class PauseMenuStyle : MonoBehaviour
{
    [System.Serializable]
    public class Item
    {
        public string labelKey;
        public Button button;
        public RectTransform rect;
        public Image slab, slash;
        public TMP_Text label;
        public bool giveUp;
        [System.NonSerialized] public Vector2 home;
    }

    [SerializeField] private CanvasGroup group;
    [SerializeField] private Image wash, halftone, slashBand, darkBand, knight, banner, flame;
    [SerializeField] private RectTransform title;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private List<Item> items = new List<Item>();
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text cardWhere, cardStats, cardWear;
    [SerializeField] private Image cardIcon;

    private static readonly Color Bone = new Color32(244, 228, 188, 255);
    private static readonly Color Ash = new Color32(150, 128, 120, 255);
    private const float Tilt = -6f;

    private readonly List<Item> _shown = new List<Item>();
    private readonly List<Vector2> _slots = new List<Vector2>(); // where the lines stand, top to bottom
    private Vector2 _darkHome, _knightHome, _cardHome, _titleHome;
    private Item _current;
    private bool _open;
    private float _t;

    public Button FirstButton => items.Count > 0 ? items[0].button : null;
    public CanvasGroup Group => group;

    private void Awake()
    {
        foreach (Item it in items)
        {
            it.home = it.rect.anchoredPosition;
            _slots.Add(it.home);
            Item captured = it;
            // The pointer picks a line the way the pad does, so the two never disagree about which one is chosen.
            var trigger = it.button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(captured.button.gameObject); Choose(captured); });
            trigger.triggers.Add(enter);
            it.button.onClick.AddListener(() => Confirm(captured));
        }
        _darkHome = darkBand.rectTransform.anchoredPosition;
        _knightHome = knight.rectTransform.anchoredPosition;
        _cardHome = card.anchoredPosition;
        _titleHome = title.anchoredPosition;
    }

    // ---------------------------------------------------------------- opening and closing

    public void Open()
    {
        string scene = SceneManager.GetActiveScene().name;
        bool lobby = scene == LobbyDirector.SceneName;
        bool run = RunTracker.LevelDepth(scene) > 0;

        // Which lines there are: nothing to give up in the Library, and in the tutorial it's only a restart.
        _shown.Clear();
        foreach (Item it in items)
        {
            var sounds = it.button.GetComponent<UiSfxListener>();
            if (sounds != null) Destroy(sounds); // it has its own
            bool show = !(it.giveUp && lobby);
            it.rect.gameObject.SetActive(show);
            if (!show) continue;
            it.label.text = MetaUi.L(it.giveUp && !run ? "Meta_Pause_Restart" : it.labelKey);
            it.home = _slots[_shown.Count]; // the lines close up over one that isn't there
            _shown.Add(it);
        }
        for (int i = 0; i < _shown.Count; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit, wrapAround = true };
            nav.selectOnUp = _shown[(i - 1 + _shown.Count) % _shown.Count].button;
            nav.selectOnDown = _shown[(i + 1) % _shown.Count].button;
            _shown[i].button.navigation = nav;
        }
        titleText.text = MetaUi.L("Meta_Pause_Title");
        FillCard(lobby, run);

        _open = true;
        _current = null;
        PlayIn(); // first: it clears every running tween, the slash's pop-in included
        Choose(_shown.Count > 0 ? _shown[0] : null, quiet: true);
    }

    public void Close(System.Action done)
    {
        _open = false;
        Kill();
        Sequence s = DOTween.Sequence().SetUpdate(true);
        s.Join(group.DOFade(0f, 0.2f).SetEase(Ease.InQuad));
        s.Join(darkBand.rectTransform.DOAnchorPos(_darkHome + new Vector2(-900f, 0f), 0.2f).SetEase(Ease.InCubic));
        s.Join(knight.rectTransform.DOAnchorPos(_knightHome + new Vector2(500f, 0f), 0.2f).SetEase(Ease.InCubic));
        foreach (Item it in _shown) s.Join(it.rect.DOAnchorPos(it.home + new Vector2(-700f, 0f), 0.18f).SetEase(Ease.InBack));
        s.OnComplete(() => done?.Invoke());
    }

    private void PlayIn()
    {
        Kill();
        group.alpha = 0f;
        group.DOFade(1f, 0.12f).SetUpdate(true);

        // a red slash across the screen, then the black band it leaves
        slashBand.rectTransform.localScale = new Vector3(0f, 1f, 1f);
        slashBand.color = new Color(slashBand.color.r, slashBand.color.g, slashBand.color.b, 1f);
        slashBand.rectTransform.DOScaleX(1f, 0.16f).SetEase(Ease.OutQuad).SetUpdate(true);
        slashBand.DOFade(0.28f, 0.35f).SetDelay(0.16f).SetUpdate(true);
        darkBand.rectTransform.anchoredPosition = _darkHome + new Vector2(-1400f, 0f);
        darkBand.rectTransform.DOAnchorPos(_darkHome, 0.28f).SetDelay(0.06f).SetEase(Ease.OutCubic).SetUpdate(true);

        title.anchoredPosition = _titleHome;
        title.localScale = Vector3.one * 1.8f;
        title.DOScale(1f, 0.24f).SetDelay(0.12f).SetEase(Ease.OutBack).SetUpdate(true);

        for (int i = 0; i < _shown.Count; i++)
        {
            Item it = _shown[i];
            it.rect.anchoredPosition = it.home + new Vector2(-900f, 0f);
            it.rect.DOAnchorPos(it.home, 0.32f).SetDelay(0.1f + 0.05f * i).SetEase(Ease.OutBack).SetUpdate(true);
        }

        knight.rectTransform.anchoredPosition = _knightHome + new Vector2(700f, 0f);
        knight.rectTransform.DOAnchorPos(_knightHome, 0.34f).SetDelay(0.05f).SetEase(Ease.OutCubic).SetUpdate(true);
        card.anchoredPosition = _cardHome + new Vector2(0f, -300f);
        card.DOAnchorPos(_cardHome, 0.3f).SetDelay(0.2f).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    public void Kill()
    {
        group.DOKill();
        slashBand.DOKill();
        slashBand.rectTransform.DOKill();
        darkBand.rectTransform.DOKill();
        title.DOKill();
        knight.rectTransform.DOKill();
        card.DOKill();
        foreach (Item it in items) { it.rect.DOKill(); it.slash.rectTransform.DOKill(); it.label.DOKill(); }
    }

    private void OnDisable() => Kill();

    // ---------------------------------------------------------------- choosing

    private void Choose(Item it, bool quiet = false)
    {
        if (it == null || it == _current) return;
        _current = it;
        if (!quiet) MetaSounds.Play(MetaSounds.PauseMove);

        foreach (Item other in items)
        {
            bool on = other == it;
            other.label.text = on ? Jitter(MetaUi.L(LabelKey(other))) : MetaUi.L(LabelKey(other));
            other.label.color = on ? Bone : Ash;
            other.slash.enabled = on;
        }
        // the slash snaps in with a little squash
        RectTransform s = it.slash.rectTransform;
        s.DOKill();
        s.localScale = new Vector3(0.4f, 1.3f, 1f);
        s.DOScale(Vector3.one, 0.18f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    private string LabelKey(Item it)
    {
        if (!it.giveUp) return it.labelKey;
        return RunTracker.LevelDepth(SceneManager.GetActiveScene().name) > 0 ? it.labelKey : "Meta_Pause_Restart";
    }

    private void Confirm(Item it)
    {
        MetaSounds.Play(MetaSounds.PauseConfirm);
        it.label.color = Color.white;
        it.rect.DOKill(true);
        it.rect.DOShakeAnchorPos(0.2f, 10f, 30).SetUpdate(true);
    }

    // The chosen word jumps about: letters of mixed sizes, nudged up and down, one of them struck black.
    private static readonly int[] Sizes = { 118, 96, 128, 104, 92, 122, 100, 114 };
    private static readonly float[] Lifts = { 0.06f, -0.04f, 0.1f, -0.02f, 0.04f, -0.06f, 0.08f, 0f };

    /// <param name="shuffle">Which letter gets which size; another number, another arrangement.</param>
    public static string Jitter(string word, int shuffle = 0)
    {
        var sb = new System.Text.StringBuilder();
        int n = shuffle, black = shuffle + 1 + shuffle % Mathf.Max(1, word.Length - 1);
        for (int i = 0; i < word.Length; i++)
        {
            char c = word[i];
            if (char.IsWhiteSpace(c)) { sb.Append(c); continue; }
            string ch = c.ToString();
            if (n == black) ch = "<color=#0c0710>" + ch + "</color>"; // one letter struck black against the slash
            sb.Append($"<size={Sizes[n % Sizes.Length]}%><voffset={Lifts[n % Lifts.Length]}em>{ch}</voffset></size>");
            n++;
        }
        return sb.ToString();
    }

    private void Update()
    {
        if (!_open) return;
        _t += Time.unscaledDeltaTime;

        // The pad (and Unity's navigation) moves the selection; follow it.
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (sel != null)
            foreach (Item it in _shown)
                if (it.button.gameObject == sel && it != _current) { Choose(it); break; }

        foreach (Item it in _shown)
        {
            bool on = it == _current;
            float scale = Mathf.Lerp(it.rect.localScale.x, on ? 1.12f : 0.95f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            it.rect.localScale = new Vector3(scale, scale, 1f);
            float z = Mathf.LerpAngle(it.rect.localEulerAngles.z, on ? Tilt - 2.5f : Tilt, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            it.rect.localEulerAngles = new Vector3(0f, 0f, z);
            it.slab.color = on ? Color.white : new Color(1f, 1f, 1f, 0.85f);
        }

        if (_current != null)
        {
            // the flame stands at the chosen line's left end, flickering
            Vector3 target = _current.rect.TransformPoint(new Vector3(-_current.rect.rect.width * 0.5f - 30f, 4f, 0f));
            flame.rectTransform.position = Vector3.Lerp(flame.rectTransform.position, target, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            float f = 1f + 0.08f * Mathf.Sin(_t * 17f) + 0.05f * Mathf.Sin(_t * 31f);
            flame.rectTransform.localScale = new Vector3(1f / f, f, 1f);
        }

        // the knight breathes; the halftone creeps
        knight.rectTransform.localScale = Vector3.one * (1f + 0.012f * Mathf.Sin(_t * 1.6f));
        halftone.rectTransform.anchoredPosition = new Vector2(Mathf.Repeat(_t * 12f, 32f), Mathf.Repeat(-_t * 6f, 32f));
    }

    // ---------------------------------------------------------------- the run at a glance

    private void FillCard(bool lobby, bool run)
    {
        card.gameObject.SetActive(lobby || run);
        MetaCatalog.Accessory worn = MetaCatalog.Worn;
        cardIcon.enabled = worn != null;
        if (worn != null) cardIcon.sprite = MetaCatalog.Icon(worn.Icon);
        cardWear.text = worn != null
            ? MetaUi.L("Meta_Pause_Wearing", MetaUi.L("Meta_" + worn.Id + "_Name"), BinderyUI.Roman(MetaProgress.AccessoryRank(worn.Id)))
            : MetaUi.L("Meta_Pause_WearingNone");

        if (lobby)
        {
            cardWhere.text = MetaUi.L("Meta_Pause_Between");
            cardStats.text = MetaUi.L("Meta_Pause_Ink", MetaProgress.Ink.ToString("N0"), MetaProgress.Runs, MetaProgress.Wins);
            return;
        }
        if (!run) return;
        int depth = RunTracker.LevelDepth(SceneManager.GetActiveScene().name);
        cardWhere.text = MetaUi.L("Meta_Pause_Where", BinderyUI.Roman(depth), MetaUi.L("Meta_Depth_" + depth).ToUpperInvariant());
        RunTracker r = RunTracker.Instance;
        int secs = r != null ? Mathf.FloorToInt(r.Snapshot().seconds) : 0;
        cardStats.text = MetaUi.L("Meta_Pause_Stats", r != null ? r.Obols : 0, r != null ? r.Kills : 0, r != null ? r.RevivesLeft : 0, $"{secs / 60}:{secs % 60:00}");
    }
}
