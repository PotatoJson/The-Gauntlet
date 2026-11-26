using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A hub screen (the Codex, the Compendium, the Bindery, the gate, the chapter summary): its own overlay canvas over the
/// HUD, the game dimmed and paused behind it, the cursor free and the knight's controls held while it's up. Opens with a
/// little rise and fade, or, for a book (<see cref="CoverSprite"/>), from closed: the cover swings open, a few pages
/// riffle past, and then its contents appear. Closes on Esc / B / the close button. One at a time.
/// </summary>
public abstract class MetaScreen : MonoBehaviour
{
    public static MetaScreen Current { get; private set; }
    public static bool AnyOpen => Current != null;

    protected RectTransform Root;     // full screen, dimmed
    protected RectTransform Frame;    // what rises / opens: the art and the contents
    protected Image Backdrop;         // the art
    protected RectTransform Panel;    // the contents (Build() puts everything here)
    private CanvasGroup _group, _contents;
    private Coroutine _anim;
    private float _openedAt;
    private Vector2 _size;
    private readonly System.Collections.Generic.List<GameObject> _flaps = new System.Collections.Generic.List<GameObject>();

    /// <summary>A book's closed cover (a sprite the size of one page); null for a plain screen.</summary>
    protected virtual string CoverSprite => null;
    private const string PageSprite = "book_page";

    /// <summary>Makes a screen's canvas, dimmer, art and contents (inactive until opened).</summary>
    protected static T Create<T>(string name, string panelSprite, Vector2 panelSize) where T : MetaScreen
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        T screen = go.AddComponent<T>();
        screen._size = panelSize;
        Image dim = MetaUi.Image("Dim", go.transform, null, Vector2.zero);
        MetaUi.Stretch(dim.rectTransform);
        dim.color = new Color(0.03f, 0f, 0.02f, 0.72f);
        dim.raycastTarget = true;
        screen.Root = dim.rectTransform;
        screen._group = dim.gameObject.AddComponent<CanvasGroup>();

        screen.Frame = MetaUi.Rect("Frame", screen.Root, panelSize);
        screen.Backdrop = MetaUi.Image("Backdrop", screen.Frame, MetaUi.Sprite(panelSprite), panelSize);
        if (screen.Backdrop.sprite == null) screen.Backdrop.color = MetaUi.Parchment;
        screen.Panel = MetaUi.Rect("Contents", screen.Frame, panelSize);
        screen._contents = screen.Panel.gameObject.AddComponent<CanvasGroup>();

        screen.Build();
        go.SetActive(false);
        return screen;
    }

    protected abstract void Build();

    protected void OpenScreen()
    {
        if (Current != null && Current != this) Current.Close(true); // handing over: the cursor stays out (the altar's gem rite)
        Current = this;
        gameObject.SetActive(true);
        _openedAt = Time.unscaledTime;
        // The game pauses behind the screen, as it does behind the shrine and reward screens. (Everything here runs on
        // unscaled time, so the screen itself still animates.)
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.Suspend(this);
        if (_anim != null) StopCoroutine(_anim);
        ClearFlaps();
        _anim = StartCoroutine(CoverSprite != null && MetaUi.Sprite(CoverSprite) != null ? OpenBook() : Fade(true));
    }

    public void Close() => Close(false);

    /// <summary>Closes the screen. <paramref name="handingOver"/>: another menu takes the screen straight after (the
    /// peddler's gem cache opens the reward board), so the game stays paused and the cursor stays out. Locking and
    /// freeing the cursor in the same frame can leave it hidden.</summary>
    protected void Close(bool handingOver)
    {
        if (Current != this) return;
        Current = null;
        if (!handingOver)
        {
            Time.timeScale = 1f;
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        OnClosed();
        if (_anim != null) StopCoroutine(_anim);
        ClearFlaps();
        Backdrop.enabled = true;
        _contents.alpha = 1f;
        _anim = gameObject.activeInHierarchy ? StartCoroutine(Fade(false)) : null;
    }

    protected virtual void OnClosed() { }

    /// <summary>Called once the screen is fully open (after a book's pages have settled).</summary>
    protected virtual void OnOpened() { }

    private IEnumerator Fade(bool open)
    {
        float from = _group.alpha, to = open ? 1f : 0f;
        if (open) { Backdrop.enabled = true; _contents.alpha = 1f; Frame.anchoredPosition = Vector2.zero; }
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
        {
            float e = 1f - Mathf.Pow(1f - t, 3f);
            _group.alpha = Mathf.Lerp(from, to, e);
            Frame.localScale = Vector3.one * (open ? Mathf.Lerp(0.92f, 1f, e) : Mathf.Lerp(1f, 0.95f, e));
            Frame.anchoredPosition = new Vector2(0, open ? Mathf.Lerp(-30f, 0f, e) : Mathf.Lerp(0f, -20f, e));
            yield return null;
        }
        _group.alpha = to;
        Frame.localScale = Vector3.one;
        Frame.anchoredPosition = Vector2.zero;
        if (!open) gameObject.SetActive(false);
        else OnOpened();
        _anim = null;
    }

    // ---------------- a book opening
    private IEnumerator OpenBook()
    {
        float half = _size.x * 0.5f;
        Backdrop.enabled = false;
        _contents.alpha = 0f;
        _contents.blocksRaycasts = false;
        Frame.localScale = Vector3.one;

        // The closed book: its cover on the right half (spine at the middle), the whole slid left so it's centred.
        Image cover = Flap(CoverSprite, half);
        Frame.anchoredPosition = new Vector2(-half * 0.5f, -20f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.3f)
        {
            float e = 1f - Mathf.Pow(1f - t, 3f);
            _group.alpha = e;
            Frame.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, e);
            Frame.anchoredPosition = new Vector2(-half * 0.5f, Mathf.Lerp(-20f, 0f, e));
            yield return null;
        }
        _group.alpha = 1f;
        Frame.localScale = Vector3.one;
        yield return WaitReal(0.12f);

        // The cover swings over to the left, the book sliding to the centre as it opens; past the upright, its inside
        // (a flyleaf) shows and the open spread appears underneath.
        MetaSounds.Play(MetaSounds.PageTurn);
        bool swapped = false;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.55f)
        {
            float e = t * t * (3f - 2f * t);
            Turn(cover, e);
            Frame.anchoredPosition = new Vector2(Mathf.Lerp(-half * 0.5f, 0f, e), 0f);
            if (!swapped && e >= 0.5f)
            {
                swapped = true;
                cover.sprite = MetaUi.Sprite(PageSprite) ?? cover.sprite;
                Backdrop.enabled = true;
            }
            yield return null;
        }
        Frame.anchoredPosition = Vector2.zero;
        ClearFlaps();

        // A few pages riffle past.
        for (int i = 0; i < 3; i++)
        {
            Image page = Flap(PageSprite, half);
            MetaSounds.Play(MetaSounds.PageTurn);
            float dur = 0.2f - i * 0.03f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / dur)
            {
                Turn(page, t);
                yield return null;
            }
            ClearFlaps();
        }

        // The contents ink themselves in.
        _contents.blocksRaycasts = true;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
        {
            _contents.alpha = t;
            yield return null;
        }
        _contents.alpha = 1f;
        OnOpened();
        _anim = null;
    }

    // One leaf turning over the spine: 0 lying on the right, 0.5 upright (edge on), 1 lying on the left.
    private static void Turn(Image leaf, float t)
    {
        float c = Mathf.Cos(t * Mathf.PI);
        leaf.rectTransform.localScale = new Vector3(c, 1f + 0.06f * Mathf.Sin(t * Mathf.PI), 1f); // a little lift as it rises
        float shade = Mathf.Lerp(1f, 0.55f, Mathf.Sin(t * Mathf.PI));
        leaf.color = new Color(shade, shade, shade, 1f);
    }

    private Image Flap(string sprite, float width)
    {
        Image img = MetaUi.Image("Leaf", Frame, MetaUi.Sprite(sprite), new Vector2(width, _size.y));
        RectTransform rt = img.rectTransform;
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        _flaps.Add(img.gameObject);
        return img;
    }

    private void ClearFlaps()
    {
        foreach (GameObject f in _flaps) if (f != null) Destroy(f);
        _flaps.Clear();
    }

    private static IEnumerator WaitReal(float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null;
    }

    protected virtual void Update()
    {
        if (Current != this || Time.unscaledTime - _openedAt < 0.2f) return;
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                 || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back) Close();
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
            Time.timeScale = 1f;
            if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);
        }
    }

    /// <summary>Hover to preview, click (or move the pad's selection) to choose: wires one entry's events.</summary>
    protected static void PreviewAndChoose(GameObject entry, System.Action preview, System.Action unpreview, System.Action choose)
    {
        var trigger = entry.AddComponent<EventTrigger>();
        void On(EventTriggerType type, System.Action act)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => act());
            trigger.triggers.Add(e);
        }
        On(EventTriggerType.PointerEnter, preview);
        On(EventTriggerType.PointerExit, unpreview);
        On(EventTriggerType.Select, choose);
        if (entry.TryGetComponent(out Button b)) b.onClick.AddListener(() => choose());
    }

    /// <summary>A little ink burst on the UI (for buying and inscribing).</summary>
    protected IEnumerator Splash(RectTransform at, Color colour)
    {
        var dots = new RectTransform[14];
        var vel = new Vector2[dots.Length];
        for (int i = 0; i < dots.Length; i++)
        {
            Image d = MetaUi.Image("Ink", at, MetaUi.Sprite("pip_full"), Vector2.one * Random.Range(10f, 22f));
            d.color = colour;
            dots[i] = d.rectTransform;
            float a = Random.value * Mathf.PI * 2f;
            vel[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(180f, 420f);
        }
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < dots.Length; i++)
            {
                vel[i] *= 1f - 4f * Time.unscaledDeltaTime;
                vel[i].y -= 600f * Time.unscaledDeltaTime;
                dots[i].anchoredPosition += vel[i] * Time.unscaledDeltaTime;
                dots[i].localScale = Vector3.one * (1f - t / 0.6f);
            }
            yield return null;
        }
        foreach (RectTransform d in dots) Destroy(d.gameObject);
    }

    /// <summary>A quick "pop" scale on something that just changed.</summary>
    protected IEnumerator Pop(Transform t, float amount = 0.25f)
    {
        for (float x = 0f; x < 1f; x += Time.unscaledDeltaTime / 0.25f)
        {
            t.localScale = Vector3.one * (1f + amount * Mathf.Sin(x * Mathf.PI));
            yield return null;
        }
        t.localScale = Vector3.one;
    }
}
