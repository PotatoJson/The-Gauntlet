using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A banner that unrolls at the top of the screen for a moment: an icon, a title and a line. Used when the worn
/// accessory makes its pick ("Fletcher's Quill — the Spirit Bow, as promised") and when the Epilogue page saves the
/// knight. One at a time; a new one replaces the old.
/// </summary>
public class MetaBanner : MonoBehaviour
{
    private static MetaBanner _instance;

    private RectTransform _plate;
    private Image _icon;
    private TMP_Text _title, _line;
    private CanvasGroup _group;
    private Coroutine _showing;

    public static void Show(Sprite icon, string title, string line, Color tint)
    {
        if (_instance == null)
        {
            var go = new GameObject("[MetaBanner]", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _instance = go.AddComponent<MetaBanner>();
            _instance.Build();
        }
        _instance.Play(icon, title, line, tint);
    }

    private void Build()
    {
        Image plate = MetaUi.Image("Banner", transform, MetaUi.Sprite("ui_banner"), new Vector2(820, 130));
        if (plate.sprite == null) plate.color = new Color(0.1f, 0.03f, 0.06f, 0.9f);
        _plate = plate.rectTransform;
        _plate.anchorMin = _plate.anchorMax = new Vector2(0.5f, 1f);
        _plate.pivot = new Vector2(0.5f, 1f);
        _plate.anchoredPosition = new Vector2(0, -40);
        _group = _plate.gameObject.AddComponent<CanvasGroup>();
        _group.alpha = 0f;

        _icon = MetaUi.Image("Icon", _plate, null, new Vector2(84, 84));
        _icon.rectTransform.anchoredPosition = new Vector2(-320, 0);
        _icon.preserveAspect = true;

        _title = MetaUi.Text("Title", _plate, new Vector2(50, 22), new Vector2(620, 50), 38, TextAlignmentOptions.Left);
        _line = MetaUi.Text("Line", _plate, new Vector2(50, -24), new Vector2(620, 44), 26, TextAlignmentOptions.Left);
        _title.color = MetaUi.Gold;
        _line.color = MetaUi.Parchment;
    }

    private void Play(Sprite icon, string title, string line, Color tint)
    {
        _icon.sprite = icon;
        _icon.enabled = icon != null;
        _icon.color = Color.white;
        _title.text = title;
        _title.color = Color.Lerp(MetaUi.Gold, tint, 0.35f);
        _line.text = line;
        if (_showing != null) StopCoroutine(_showing);
        _showing = StartCoroutine(Run());
        MetaSounds.Play(MetaSounds.Banner);
    }

    private IEnumerator Run()
    {
        // Unrolls (scales open sideways), holds, fades. Unscaled: menus and slow-motion don't stall it.
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.3f);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            _plate.localScale = new Vector3(Mathf.Lerp(0.2f, 1f, e), 1f, 1f);
            _group.alpha = e;
            _icon.rectTransform.localScale = Vector3.one * (1f + 0.4f * Mathf.Sin(t * Mathf.PI));
            yield return null;
        }
        yield return new WaitForSecondsRealtime(2.6f);
        while (_group.alpha > 0f)
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, 0f, Time.unscaledDeltaTime / 0.5f);
            yield return null;
        }
        _showing = null;
    }
}

