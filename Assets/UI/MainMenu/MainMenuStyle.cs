using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The title screen's look, cut from the same cloth as the pause menu (<see cref="PauseMenuStyle"/>): the title art
/// taken apart into the knight, the demons, the hands and the strap, each straining on its own inside a boiling black
/// cut-out, over a red field with turning rays and running type; the choices down a diagonal on a black band; a ticker
/// along the bottom; and claw-bars that swallow the screen on the way out. Built by Tools > Lobby > Build Main Menu;
/// <see cref="MainMenuManager"/> still does what each choice does. With Reduce Motion on, it all holds still.
/// </summary>
public class MainMenuStyle : MonoBehaviour
{
    [System.Serializable]
    public class Item
    {
        public string labelKey;
        public Button button;
        public RectTransform rect;
        public Image slab, slash;
        public TMP_Text label;
        public bool onlyWithGame; // Continue
        [System.NonSerialized] public Vector2 home;
        [System.NonSerialized] public string word;
    }

    /// <summary>A piece of the title art: how it breathes, how it strains when the demons pull, how far it follows the pointer.</summary>
    [System.Serializable]
    public class Layer
    {
        public RectTransform rect;
        public Vector2 sway, tug, enterFrom;
        public float turn, depth, phase;
        [System.NonSerialized] public Vector2 home, offset;
    }

    [Header("The field")]
    [SerializeField] private RectTransform rays;
    [SerializeField] private RectTransform halftone, band, typeRun;
    [SerializeField] private TMP_Text typeText, ghost;
    [SerializeField] private Image flash;

    [Header("The art")]
    [SerializeField] private RectTransform art;
    [SerializeField] private Image matte;
    [SerializeField] private Sprite[] matteFrames;
    [SerializeField] private List<Layer> layers = new List<Layer>();
    [SerializeField] private RectTransform[] eyes;

    [Header("The choices (hidden while Settings is open)")]
    [SerializeField] private GameObject column;
    [SerializeField] private RectTransform logo;
    [SerializeField] private List<Item> items = new List<Item>();
    [SerializeField] private Image flame;
    [SerializeField] private RectTransform card;
    [SerializeField] private TMP_Text cardWhere, cardStats;

    [Header("Over everything")]
    [SerializeField] private RectTransform ticker;
    [SerializeField] private TMP_Text tickerText;
    [SerializeField] private RectTransform emberRoot;
    [SerializeField] private RectTransform[] wipeBars;

    private static readonly Color Bone = new Color32(244, 228, 188, 255);
    private static readonly Color Ash = new Color32(150, 128, 120, 255);
    private const float Tilt = -6f;
    private const int EmberCount = 30;

    private readonly List<Item> _shown = new List<Item>();
    private readonly List<Vector2> _slots = new List<Vector2>();
    private readonly List<(RectTransform rt, float speed, float sway, float phase)> _embers = new List<(RectTransform, float, float, float)>();
    private Vector2 _bandHome, _logoHome, _cardHome, _ghostHome, _look;
    private CanvasGroup _columnGroup;
    private Item _current;
    private bool _open, _leaving;
    private float _t, _nextTug = 4f, _nextShuffle, _tickerWidth, _typeWidth;
    private int _shuffle;
    private TMP_FontAsset _font; // the one the running words were measured in

    /// <summary>The logo, choices and card: what Settings takes the place of.</summary>
    public GameObject Column => column;

    /// <summary>The font its words are in: the language's, once the swap has come through.</summary>
    public TMP_FontAsset Font => tickerText.font;

    private static bool Still => GauntletScreenFx.ReduceMotion;

    private void Awake()
    {
        foreach (Item it in items)
        {
            _slots.Add(it.rect.anchoredPosition);
            Item captured = it;
            // The pointer picks a line the way the pad does, so the two never disagree about which one is chosen.
            var trigger = it.button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (!_leaving) { Select(captured); Choose(captured); } });
            trigger.triggers.Add(enter);
            it.button.onClick.AddListener(() => Confirm(captured));
        }
        foreach (Layer l in layers) l.home = l.rect.anchoredPosition;
        _bandHome = band.anchoredPosition;
        _logoHome = logo.anchoredPosition;
        _cardHome = card.anchoredPosition;
        _ghostHome = ghost.rectTransform.anchoredPosition;
        foreach (RectTransform bar in wipeBars) bar.localScale = new Vector3(0f, 1f, 1f);
        flash.color = Color.clear;
        _columnGroup = column.AddComponent<CanvasGroup>();
        _columnGroup.alpha = 0f; // nothing to read until Open writes it
        ticker.localScale = new Vector3(0f, 1f, 1f);
    }

    private void OnDisable() => Kill();

    private void Kill()
    {
        foreach (Item it in items) { it.rect.DOKill(); it.slash.rectTransform.DOKill(); }
        foreach (RectTransform r in new[] { logo, card, band, rays, ticker, art }) r.DOKill();
        ghost.rectTransform.DOKill();
        flash.DOKill();
        foreach (RectTransform bar in wipeBars) bar.DOKill();
        DOTween.Kill(this);
    }

    // ---------------------------------------------------------------- coming in

    /// <summary>The title screen arrives. Continue is there only if there is a game to go back to, and then it's first.</summary>
    public void Open(bool canContinue)
    {
        _shown.Clear();
        foreach (Item it in items)
        {
            var sounds = it.button.GetComponent<UiSfxListener>();
            if (sounds != null) Destroy(sounds); // it has its own
            bool show = canContinue || !it.onlyWithGame;
            it.rect.gameObject.SetActive(show);
            if (!show) continue;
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
        card.gameObject.SetActive(canContinue);
        MakeEmbers();
        Words();

        _open = true;
        _columnGroup.alpha = 1f;
        PlayField();
        PlayLines(0.35f);
        Choose(_shown[0], quiet: true);
        Select(_shown[0]);
    }

    /// <summary>Back from Settings.</summary>
    public void Return()
    {
        PlayLines(0f);
        Select(_current ?? _shown[0]);
    }

    private void Words()
    {
        foreach (Item it in _shown)
        {
            it.word = MetaUi.L(it.labelKey);
            it.label.text = it == _current ? PauseMenuStyle.Jitter(it.word, _shuffle) : it.word;
        }
        if (_current != null) ghost.text = _current.word;
        _font = tickerText.font;
        string gap = "   ///   ";
        tickerText.text = Repeat("HELLBENT" + gap + MetaUi.L("Meta_Scribe_Hi_1") + gap + MetaUi.L("Meta_Gate_Sub") + gap + MetaUi.L("Meta_Scribe_Hi_3") + gap, tickerText, 2600f, out _tickerWidth);
        typeText.text = Repeat("HELLBENT  ", typeText, 3400f, out _typeWidth);
        FillCard();
    }

    // Enough copies of the words to cover the strip with one to spare; width is one copy's, so scrolling by it loops.
    private static string Repeat(string words, TMP_Text text, float cover, out float width)
    {
        width = Mathf.Max(50f, text.GetPreferredValues(words + words).x - text.GetPreferredValues(words).x);
        var sb = new System.Text.StringBuilder();
        for (float x = 0f; x < cover + width; x += width) sb.Append(words);
        return sb.ToString();
    }

    private void PlayField()
    {
        foreach (Layer l in layers)
        {
            l.offset = l.enterFrom;
            float delay = 0.12f + 0.07f * layers.IndexOf(l);
            Layer captured = l;
            DOTween.To(() => captured.offset, v => captured.offset = v, Vector2.zero, 0.5f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetTarget(this);
        }
        band.anchoredPosition = _bandHome + new Vector2(-1500f, 0f);
        band.DOAnchorPos(_bandHome, 0.35f).SetDelay(0.08f).SetEase(Ease.OutCubic).SetUpdate(true);
        ticker.localScale = new Vector3(0f, 1f, 1f);
        ticker.DOScaleX(1f, 0.3f).SetDelay(0.45f).SetEase(Ease.OutCubic).SetUpdate(true);
        if (Still) return;

        // Rays burst open, and the moment the demons have him there's a flash and everything jolts.
        rays.localScale = Vector3.one * 0.2f;
        rays.DOScale(1f, 0.7f).SetEase(Ease.OutExpo).SetUpdate(true);
        DOVirtual.DelayedCall(0.5f, () =>
        {
            flash.color = new Color(1f, 0.93f, 0.8f, 0.4f);
            flash.DOFade(0f, 0.3f).SetUpdate(true);
            art.DOShakeAnchorPos(0.35f, 22f, 28).SetUpdate(true);
            MetaSounds.Play(MetaSounds.PauseOpen);
        }, true).SetTarget(this);
    }

    private void PlayLines(float delay)
    {
        logo.DOKill();
        logo.anchoredPosition = _logoHome;
        logo.localScale = Vector3.one * 1.7f;
        logo.DOScale(1f, 0.28f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true);
        for (int i = 0; i < _shown.Count; i++)
        {
            Item it = _shown[i];
            it.rect.DOKill();
            it.rect.anchoredPosition = it.home + new Vector2(-1000f, 0f);
            it.rect.DOAnchorPos(it.home, 0.34f).SetDelay(delay + 0.08f + 0.055f * i).SetEase(Ease.OutBack).SetUpdate(true);
        }
        card.DOKill();
        card.anchoredPosition = _cardHome + new Vector2(0f, -320f);
        card.DOAnchorPos(_cardHome, 0.3f).SetDelay(delay + 0.3f).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    // ---------------------------------------------------------------- choosing

    private static void Select(Item it)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(it.button.gameObject);
    }

    private void Choose(Item it, bool quiet = false)
    {
        if (it == null || it == _current) return;
        _current = it;
        _shuffle++;
        if (!quiet) MetaSounds.Play(MetaSounds.PauseMove);

        foreach (Item other in _shown)
        {
            bool on = other == it;
            other.label.text = on ? PauseMenuStyle.Jitter(other.word, _shuffle) : other.word;
            other.label.color = on ? Bone : Ash;
            other.slash.enabled = on;
        }
        RectTransform s = it.slash.rectTransform;
        s.DOKill();
        s.localScale = new Vector3(0.4f, 1.3f, 1f);
        s.DOScale(Vector3.one, 0.18f).SetEase(Ease.OutBack).SetUpdate(true);

        // its name, huge and dark, whips in behind the list
        RectTransform g = ghost.rectTransform;
        ghost.text = it.word;
        g.DOKill();
        g.anchoredPosition = _ghostHome + new Vector2(Still ? 0f : 420f, 0f);
        g.DOAnchorPos(_ghostHome, 0.25f).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    private void Confirm(Item it)
    {
        MetaSounds.Play(MetaSounds.PauseConfirm);
        it.rect.DOComplete();
        it.rect.DOShakeAnchorPos(0.2f, 10f, 30).SetUpdate(true).OnComplete(() => it.rect.anchoredPosition = it.home);
    }

    /// <summary>The way out: claw-bars sweep across and close over the screen, then <paramref name="then"/>.</summary>
    public void PlayOut(System.Action then)
    {
        _leaving = true;
        const float each = 0.26f, step = 0.06f;
        for (int i = 0; i < wipeBars.Length; i++)
            wipeBars[i].DOScaleX(1f, each).SetDelay(step * ((i * 2) % wipeBars.Length)).SetEase(Ease.InCubic).SetUpdate(true);
        DOVirtual.DelayedCall(each + step * wipeBars.Length, () => then(), true).SetTarget(this);
    }

    // ---------------------------------------------------------------- moving

    private void Update()
    {
        if (!_open) return;
        float dt = Time.unscaledDeltaTime;
        _t += dt;
        FollowSelection();
        MoveLines(dt);
        MoveArt(dt);

        halftone.anchoredPosition = new Vector2(halftone.anchoredPosition.x, Still ? 0f : Mathf.Repeat(_t * 14f, 32f));
        ticker.GetChild(0).localPosition = new Vector3(Still ? 0f : -Mathf.Repeat(_t * 90f, _tickerWidth), 0f, 0f);
        typeRun.GetChild(0).localPosition = new Vector3(Still ? 0f : -Mathf.Repeat(_t * 46f, _typeWidth), 0f, 0f);
        if (Still) return;

        rays.Rotate(0f, 0f, -4f * dt);
        for (int i = 0; i < _embers.Count; i++)
        {
            var (rt, speed, sway, phase) = _embers[i];
            Vector2 p = rt.anchoredPosition;
            p.y += speed * dt;
            p.x += Mathf.Sin(_t * 1.3f + phase) * sway * dt;
            if (p.y > 580f) p = new Vector2(UnityEngine.Random.Range(-980f, 980f), -580f);
            rt.anchoredPosition = p;
            rt.localEulerAngles = new Vector3(0f, 0f, 45f + _t * speed);
            rt.localScale = Vector3.one * (0.7f + 0.4f * Mathf.Sin(_t * 5f + phase));
        }
    }

    // Late, so a language's font and its words change in the same frame.
    private void LateUpdate()
    {
        if (_open && tickerText.font != _font) Words();
    }

    // The pad and keyboard move Unity's selection, and this follows it. A press with nothing selected (the mouse
    // clicked on empty space) takes it up again.
    private void FollowSelection()
    {
        if (_leaving || !column.activeInHierarchy || ConfirmDialog.Busy || EventSystem.current == null) return;
        GameObject sel = EventSystem.current.currentSelectedGameObject;
        if (sel == null)
        {
            bool press = (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                      || (Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame);
            if (press) Select(_current);
            return;
        }
        foreach (Item it in _shown)
            if (it.button.gameObject == sel && it != _current) { Choose(it); break; }
    }

    private void MoveLines(float dt)
    {
        float k = 1f - Mathf.Exp(-14f * dt);
        foreach (Item it in _shown)
        {
            bool on = it == _current;
            float scale = Mathf.Lerp(it.rect.localScale.x, on ? 1.12f : 0.95f, k);
            it.rect.localScale = new Vector3(scale, scale, 1f);
            it.rect.localEulerAngles = new Vector3(0f, 0f, Mathf.LerpAngle(it.rect.localEulerAngles.z, on ? Tilt - 2.5f : Tilt, k));
            it.slab.color = on ? Color.white : new Color(1f, 1f, 1f, 0.85f);
        }
        if (_current == null || !column.activeInHierarchy) return;

        // the chosen word's letters keep changing places
        if (!Still && _t > _nextShuffle)
        {
            _nextShuffle = _t + 0.55f;
            _current.label.text = PauseMenuStyle.Jitter(_current.word, ++_shuffle);
        }
        Vector3 target = _current.rect.TransformPoint(new Vector3(-_current.rect.rect.width * 0.5f - 26f, 4f, 0f));
        flame.rectTransform.position = Vector3.Lerp(flame.rectTransform.position, target, 1f - Mathf.Exp(-20f * dt));
        float f = 1f + 0.08f * Mathf.Sin(_t * 17f) + 0.05f * Mathf.Sin(_t * 31f);
        flame.rectTransform.localScale = new Vector3(1f / f, f, 1f);
        logo.localEulerAngles = new Vector3(0f, 0f, Still ? 3f : 3f + 0.8f * Mathf.Sin(_t * 1.1f));
    }

    private void MoveArt(float dt)
    {
        matte.sprite = matteFrames[Still ? 0 : (int)(_t * 7f) % matteFrames.Length]; // the cut-out's edge boils

        // the pieces follow the pointer at their own depth; on the pad they drift by themselves
        Vector2 look = new Vector2(Mathf.Sin(_t * 0.4f), Mathf.Sin(_t * 0.31f)) * 0.5f;
        if (Mouse.current != null && !InputHelper.IsGamepadLastUsed())
        {
            Vector2 m = Mouse.current.position.ReadValue();
            look = new Vector2(Mathf.Clamp(m.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(m.y / Screen.height * 2f - 1f, -1f, 1f));
        }
        _look = Vector2.Lerp(_look, Still ? Vector2.zero : look, 1f - Mathf.Exp(-5f * dt));

        foreach (Layer l in layers)
        {
            float w = Still ? 0f : Mathf.Sin(_t * 1.5f + l.phase);
            l.rect.anchoredPosition = l.home + l.offset + l.sway * w - _look * l.depth;
            l.rect.localEulerAngles = new Vector3(0f, 0f, l.turn * w);
        }

        if (Still || _t < _nextTug) return;
        _nextTug = _t + UnityEngine.Random.Range(3.5f, 6.5f);
        // every so often they pull: each piece is yanked its own way and springs back, and his eyes flare
        foreach (Layer l in layers)
        {
            Layer captured = l;
            DOTween.Punch(() => captured.offset, v => captured.offset = v, l.tug, 0.7f, 6, 0.6f).SetUpdate(true).SetTarget(this);
        }
        foreach (RectTransform eye in eyes)
        {
            eye.DOComplete();
            eye.DOPunchScale(new Vector3(0.5f, 1.2f, 0f), 0.7f, 5).SetUpdate(true);
        }
        logo.DOShakeAnchorPos(0.3f, 7f, 30).SetUpdate(true).OnComplete(() => logo.anchoredPosition = _logoHome);
    }

    private void MakeEmbers()
    {
        Color[] colours = { new Color(0.95f, 0.35f, 0.12f), new Color(0.75f, 0.1f, 0.08f), new Color(0.96f, 0.85f, 0.6f) };
        for (int i = _embers.Count; i < EmberCount; i++)
        {
            float size = UnityEngine.Random.Range(5f, 14f);
            Image e = MetaUi.Image("Ember", emberRoot, null, new Vector2(size, size));
            e.color = colours[i % colours.Length];
            e.rectTransform.anchoredPosition = new Vector2(UnityEngine.Random.Range(-980f, 980f), UnityEngine.Random.Range(-560f, 560f));
            _embers.Add((e.rectTransform, UnityEngine.Random.Range(35f, 130f), UnityEngine.Random.Range(8f, 40f), UnityEngine.Random.Range(0f, 6f)));
        }
    }

    // ---------------------------------------------------------------- where Continue leads

    private void FillCard()
    {
        if (!card.gameObject.activeSelf) return;
        GameSaveData save = SaveManager.Instance != null ? SaveManager.Instance.PeekSave() : null;
        int depth = save != null ? RunTracker.LevelDepth(save.sceneName) : 0;
        if (depth > 0)
        {
            int secs = Mathf.FloorToInt(save.run.seconds);
            cardWhere.text = MetaUi.L("Meta_Pause_Where", BinderyUI.Roman(depth), MetaUi.L("Meta_Depth_" + depth).ToUpperInvariant());
            cardStats.text = MetaUi.L("Meta_Pause_Stats", save.run.obols, save.run.kills, save.run.revivesLeft, $"{secs / 60}:{secs % 60:00}");
            return;
        }
        cardWhere.text = MetaUi.L(MetaProgress.LibraryReached ? "Meta_Pause_Between" : "Meta_Title_Opening");
        cardStats.text = MetaUi.L("Meta_Pause_Ink", MetaProgress.Ink.ToString("N0"), MetaProgress.Runs, MetaProgress.Wins);
    }
}
