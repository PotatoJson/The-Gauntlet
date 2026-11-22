using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Small builders for the hub's screens (made in code, like the shrine screen): rects, images, buttons, and text in
/// the game's pixel font that swaps per language like the rest of the UI. Strings come from the "Meta" table, art from
/// Resources/Meta/UI and Resources/Meta/Icons.
/// </summary>
public static class MetaUi
{
    public const string Table = "Meta";

    private static LocalizedTmpFont _fontRef;
    private static TMP_FontAsset _font;

    public static readonly Color Parchment = new Color(0.96f, 0.9f, 0.76f);
    public static readonly Color InkBrown = new Color(0.22f, 0.12f, 0.08f);
    public static readonly Color Blood = new Color(0.62f, 0.08f, 0.06f);
    public static readonly Color Gold = new Color(1f, 0.8f, 0.35f);
    public static readonly Color Faded = new Color(0.45f, 0.38f, 0.32f);

    /// <summary>The game's UI font (and its per-language swap), taken from any localized text in the scene.</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            // In play, the current language's, straight away: waiting for the swap would show a frame of empty boxes.
            if (Application.isPlaying)
            {
                var localized = LocalizationSettings.AssetDatabase.GetLocalizedAsset<TMP_FontAsset>("UIFonts", "MainFont");
                if (localized != null) return localized;
            }
            if (_font == null)
            {
                LocalizedFontAsset any = Object.FindAnyObjectByType<LocalizedFontAsset>(FindObjectsInactive.Include);
                if (any != null)
                {
                    _fontRef = any.AssetReference;
                    TMP_Text t = any.GetComponent<TMP_Text>();
                    if (t != null) _font = t.font;
                }
            }
            return _font;
        }
    }

    public static string L(string key) => LocalizationSettings.StringDatabase.GetLocalizedString(Table, key);
    public static string L(string key, params object[] args) => LocalizationSettings.StringDatabase.GetLocalizedString(Table, key, args);

    private static System.Collections.Generic.Dictionary<string, Sprite> _sprites;

    /// <summary>A sprite from the hub's art (Resources/Meta: sheets sliced into named sprites), or null.</summary>
    public static Sprite Sprite(string name)
    {
        if (_sprites == null)
        {
            _sprites = new System.Collections.Generic.Dictionary<string, Sprite>();
            foreach (Sprite s in Resources.LoadAll<Sprite>("Meta")) _sprites[s.name] = s;
        }
        return name != null && _sprites.TryGetValue(name, out Sprite found) ? found : null;
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        return rt;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static Image Image(string name, Transform parent, Sprite sprite, Vector2 size)
    {
        RectTransform rt = Rect(name, parent, size);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
        return img;
    }

    public static TMP_Text Text(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
    {
        RectTransform rt = Rect(name, parent, size);
        rt.anchoredPosition = pos;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = Font;
        if (font != null) t.font = font;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = InkBrown;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        if (Application.isPlaying) LocalizedFontAsset.Add(t);
        else if (_fontRef != null) rt.gameObject.AddComponent<LocalizedFontAsset>().AssetReference = _fontRef;
        return t;
    }

    /// <summary>A button on a sprite (or a flat colour), with a label.</summary>
    public static Button Button(string name, Transform parent, Vector2 pos, Vector2 size, string sprite, out TMP_Text label, float fontSize = 30)
    {
        Image img = Image(name, parent, Sprite(sprite), size);
        img.raycastTarget = true;
        if (img.sprite == null) img.color = Blood;
        img.rectTransform.anchoredPosition = pos;

        var btn = img.gameObject.AddComponent<Button>();
        Skin(btn, img, sprite);

        label = Text("Label", img.transform, Vector2.zero, size - new Vector2(16, 8), fontSize, TextAlignmentOptions.Center);
        label.color = Parchment;
        return btn;
    }

    /// <summary>The look of a button on one of the sheets' button sprites, and of its states.</summary>
    public static void Skin(Button btn, Image img, string sprite)
    {
        btn.targetGraphic = img;
        ColorBlock c = btn.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(1f, 0.85f, 0.7f);
        c.selectedColor = new Color(1f, 0.8f, 0.6f);
        c.pressedColor = new Color(0.8f, 0.6f, 0.5f);
        c.disabledColor = new Color(0.5f, 0.45f, 0.45f, 0.8f);
        c.fadeDuration = 0.08f;
        btn.colors = c;

        // Buttons drawn with their own states (lit with a gold rim under the pointer, pressed in, greyed out) swap to
        // them instead of tinting.
        Sprite hover = Sprite(sprite + "_hover");
        if (hover != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hover,
                selectedSprite = hover,
                pressedSprite = Sprite(sprite + "_pressed") ?? hover,
                disabledSprite = Sprite(sprite + "_disabled") ?? img.sprite,
            };
            img.gameObject.AddComponent<DeselectOnExit>();
        }
    }

    /// <summary>Rank pips: filled up to <paramref name="rank"/> of <paramref name="max"/>.</summary>
    public static void Pips(Transform row, int rank, int max, float size = 22f, float gap = 6f)
    {
        for (int i = row.childCount - 1; i >= 0; i--) Object.Destroy(row.GetChild(i).gameObject);
        float x0 = -(max - 1) * (size + gap) * 0.5f;
        for (int i = 0; i < max; i++)
        {
            Image pip = Image("Pip", row, Sprite(i < rank ? "pip_full" : "pip_empty"), new Vector2(size, size));
            pip.rectTransform.anchoredPosition = new Vector2(x0 + i * (size + gap), 0f);
        }
    }
}
