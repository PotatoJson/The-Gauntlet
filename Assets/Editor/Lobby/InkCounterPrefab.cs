using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the two currency counter prefabs (Assets/Prefabs/Lobby/InkCounter.prefab and ObolCounter.prefab) and puts them
/// in the HUD Canvas prefab (Assets/UI/Canvas.prefab), anchored bottom right, just above the HUD in draw order. The
/// counter itself decides where it shows (see <see cref="InkCounter"/>). Tools > Lobby > Build Ink Counter.
/// Safe to re-run: it rebuilds the prefabs and adds each to the Canvas only once.
/// </summary>
public static class InkCounterPrefab
{
    private const string CanvasPath = "Assets/UI/Canvas.prefab";
    private const string FontPath = "Assets/UI/font/pixel_english/Minecraft SDF.asset";

    [MenuItem("Tools/Lobby/Build Ink Counter")]
    public static void Build()
    {
        GameObject ink = MakePrefab("InkCounter", InkCounter.Currency.Ink, "ink", new Color(0.95f, 0.85f, 1f));
        GameObject obols = MakePrefab("ObolCounter", InkCounter.Currency.Obols, "obol", new Color(1f, 0.9f, 0.62f));

        GameObject canvas = PrefabUtility.LoadPrefabContents(CanvasPath);
        try
        {
            bool changed = false;
            foreach (GameObject prefab in new[] { ink, obols })
            {
                if (canvas.transform.Find(prefab.name) != null) continue;
                var counter = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
                counter.name = prefab.name;
                Transform hud = canvas.transform.Find("HUD");
                if (hud != null) counter.transform.SetSiblingIndex(hud.GetSiblingIndex() + 1); // over the HUD, under the menus
                changed = true;
            }
            if (changed) PrefabUtility.SaveAsPrefabAsset(canvas, CanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvas);
        }
        Debug.Log("[InkCounterPrefab] built the ink and obol counters and placed them in " + CanvasPath);
    }

    private static GameObject MakePrefab(string name, InkCounter.Currency currency, string icon, Color textColour)
    {
        Sprite Sp(string n)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Meta/" + (n == "ui_ink_plate" ? "meta_ui" : "meta_icons") + ".png"))
                if (o is Sprite s && s.name == n) return s;
            return null;
        }
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

        var root = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)root.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-36f, 90f); // above the auto-save indicator in the corner
        rt.sizeDelta = new Vector2(260f, 70f);

        var content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
        var crt = (RectTransform)content.transform;
        crt.SetParent(rt, false);
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = crt.offsetMax = Vector2.zero;
        content.GetComponent<CanvasGroup>().blocksRaycasts = false;

        var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        plate.transform.SetParent(crt, false);
        ((RectTransform)plate.transform).anchorMin = Vector2.zero;
        ((RectTransform)plate.transform).anchorMax = Vector2.one;
        ((RectTransform)plate.transform).offsetMin = ((RectTransform)plate.transform).offsetMax = Vector2.zero;
        plate.sprite = Sp("ui_ink_plate");
        plate.type = Image.Type.Sliced;
        plate.color = currency == InkCounter.Currency.Ink ? new Color(1f, 1f, 1f, 0.92f) : new Color(1f, 0.85f, 0.6f, 0.92f);
        plate.raycastTarget = false;

        var drop = new GameObject("Coin", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        drop.transform.SetParent(crt, false);
        var drt = (RectTransform)drop.transform;
        drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
        drt.anchoredPosition = new Vector2(40f, 2f);
        drt.sizeDelta = new Vector2(52f, 52f);
        drop.sprite = Sp(icon);
        drop.preserveAspect = true;
        drop.raycastTarget = false;

        var label = new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(crt, false);
        var lrt = (RectTransform)label.transform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(1f, 1f);
        lrt.offsetMin = new Vector2(76f, 4f);
        lrt.offsetMax = new Vector2(-18f, -4f);
        label.font = font;
        label.fontSize = 40;
        label.alignment = TextAlignmentOptions.Right;
        label.color = textColour;
        label.raycastTarget = false;
        label.text = "0";

        TextMeshProUGUI caption = null;
        if (currency == InkCounter.Currency.Obols)
        {
            // "next run", under the coin, in the Library only
            caption = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            caption.transform.SetParent(crt, false);
            var cr = (RectTransform)caption.transform;
            cr.anchorMin = cr.anchorMax = new Vector2(0f, 0f);
            cr.pivot = new Vector2(0f, 1f);
            cr.anchoredPosition = new Vector2(8f, -2f);
            cr.sizeDelta = new Vector2(244f, 26f);
            caption.font = font;
            caption.fontSize = 20;
            caption.alignment = TextAlignmentOptions.Left;
            caption.color = new Color(1f, 0.85f, 0.6f, 0.85f);
            caption.raycastTarget = false;
            var ls = caption.gameObject.AddComponent<UnityEngine.Localization.Components.LocalizeStringEvent>();
            ls.StringReference = new UnityEngine.Localization.LocalizedString(MetaUi.Table, "Meta_Obol_Start");
            UnityEditor.Events.UnityEventTools.AddPersistentListener(ls.OnUpdateString, caption.SetText);
        }

        var counter = root.AddComponent<InkCounter>();
        var so = new SerializedObject(counter);
        so.FindProperty("currency").enumValueIndex = (int)currency;
        so.FindProperty("content").objectReferenceValue = content;
        so.FindProperty("drop").objectReferenceValue = drt;
        so.FindProperty("amount").objectReferenceValue = label;
        so.FindProperty("caption").objectReferenceValue = caption;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, LobbyProps.PrefabDir + "/" + name + ".prefab");
        Object.DestroyImmediate(root);
        return saved;
    }
}
