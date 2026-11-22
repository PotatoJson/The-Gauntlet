using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Builds the hell pause menu (<see cref="PauseMenuStyle"/>) into the HUD Canvas prefab, beside the old card (which
/// stays, switched off at runtime, and comes back if GauntletMenu's Hell Menu field is cleared), wires each line to
/// what GauntletMenu does, and dresses the Settings panel's frame and tabs to match. Safe to re-run: the menu is
/// rebuilt in place. Tools > Lobby > Build Pause Menu.
/// </summary>
public static class PauseMenuBuilder
{
    private const string CanvasPath = "Assets/UI/Canvas.prefab";
    private const float Tilt = -6f;

    [MenuItem("Tools/Lobby/Build Pause Menu")]
    public static void Build()
    {
        // MetaUi takes the font (and its per-language swap) from a localized text in an open scene.
        if (MetaUi.Font == null) EditorSceneManager.OpenScene("Assets/Scenes/Lobby.unity");

        GameObject canvas = PrefabUtility.LoadPrefabContents(CanvasPath);
        try
        {
            GauntletMenu menu = canvas.GetComponentInChildren<GauntletMenu>(true);
            var so = new SerializedObject(menu);
            var pause = ((GameObject)so.FindProperty("menuCanvas").objectReferenceValue).transform;

            Transform old = pause.Find("HellPauseMenu");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            PauseMenuStyle style = BuildMenu(pause, menu);
            style.transform.SetAsLastSibling();
            so.FindProperty("hellMenu").objectReferenceValue = style;
            so.ApplyModifiedPropertiesWithoutUndo();

            DressSettings((RectTransform)so.FindProperty("settingsPanel").objectReferenceValue);
            PrefabUtility.SaveAsPrefabAsset(canvas, CanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(canvas);
        }
        Debug.Log("[PauseMenuBuilder] built the hell pause menu into " + CanvasPath);
    }

    private static PauseMenuStyle BuildMenu(Transform pause, GauntletMenu menu)
    {
        RectTransform root = MetaUi.Rect("HellPauseMenu", pause, Vector2.zero);
        MetaUi.Stretch(root);
        var group = root.gameObject.AddComponent<CanvasGroup>();

        Image wash = MetaUi.Image("Wash", root, null, Vector2.zero);
        MetaUi.Stretch(wash.rectTransform);
        wash.color = new Color(0.2f, 0.02f, 0.04f, 0.66f);
        wash.raycastTarget = true; // the game behind can't be clicked

        Image halftone = MetaUi.Image("Halftone", root, MetaUi.Sprite("pause_halftone"), Vector2.zero);
        MetaUi.Stretch(halftone.rectTransform);
        halftone.rectTransform.offsetMin = new Vector2(-64f, -64f);
        halftone.rectTransform.offsetMax = new Vector2(64f, 64f);
        halftone.type = Image.Type.Tiled;
        halftone.pixelsPerUnitMultiplier = 0.5f;
        halftone.color = new Color(1f, 1f, 1f, 0.3f);

        Image slashBand = MetaUi.Image("Slash Band", root, null, new Vector2(2700f, 150f));
        slashBand.color = new Color(0.84f, 0.23f, 0.14f, 1f);
        slashBand.rectTransform.pivot = new Vector2(0f, 0.5f);
        slashBand.rectTransform.anchoredPosition = new Vector2(-1320f, 60f);
        slashBand.rectTransform.localEulerAngles = new Vector3(0f, 0f, 12f);

        Image darkBand = MetaUi.Image("Dark Band", root, null, new Vector2(1250f, 1700f));
        darkBand.color = new Color(0.05f, 0.03f, 0.06f, 0.9f);
        darkBand.rectTransform.anchoredPosition = new Vector2(-600f, 0f);
        darkBand.rectTransform.localEulerAngles = new Vector3(0f, 0f, Tilt * 2f);

        Image banner = MetaUi.Image("Banner", root, MetaUi.Sprite("pause_slash"), new Vector2(1100f, 260f));
        banner.color = new Color(0.09f, 0.04f, 0.06f, 0.92f); // dark, so the red knight stands out against it
        banner.rectTransform.anchoredPosition = new Vector2(560f, 20f);
        banner.rectTransform.localEulerAngles = new Vector3(0f, 0f, 76f);

        Image knight = MetaUi.Image("Knight", root, MetaUi.Sprite("pause_knight"), new Vector2(620f, 930f));
        knight.preserveAspect = true;
        knight.rectTransform.anchoredPosition = new Vector2(560f, -60f);

        // the title, stamped on a torn bone strip
        Image plate = MetaUi.Image("Title", root, MetaUi.Sprite("pause_plate"), new Vector2(860f, 124f));
        plate.rectTransform.anchoredPosition = new Vector2(-470f, 390f);
        plate.rectTransform.localEulerAngles = new Vector3(0f, 0f, Tilt);
        TMP_Text titleText = MetaUi.Text("Text", plate.transform, new Vector2(0f, -2f), new Vector2(820f, 110f), 64, TextAlignmentOptions.Center);
        titleText.color = new Color32(12, 7, 16, 255);
        titleText.text = "THE KNIGHT RESTS";

        var style = root.gameObject.AddComponent<PauseMenuStyle>();
        var sso = new SerializedObject(style);

        (string key, UnityAction act, bool giveUp)[] lines =
        {
            ("Meta_Pause_Resume", menu.ResumeGame, false),
            ("Meta_Pause_Settings", menu.OpenSettings, false),
            ("Meta_Pause_GiveUp", menu.RestartGame, true),
            ("Meta_Pause_MainMenu", menu.ReturnToMainMenu, false),
            ("Meta_Pause_Quit", menu.QuitGame, false),
        };
        SerializedProperty items = sso.FindProperty("items");
        items.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            Vector2 pos = new Vector2(-560f + i * 40f, 205f - i * 108f);
            Image slab = MetaUi.Image(lines[i].key.Replace("Meta_Pause_", ""), root, MetaUi.Sprite("pause_slab"), new Vector2(560f, 88f));
            slab.rectTransform.anchoredPosition = pos;
            slab.rectTransform.localEulerAngles = new Vector3(0f, 0f, Tilt);
            slab.raycastTarget = true;
            var button = slab.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // the style draws the states
            button.targetGraphic = slab;
            UnityEventTools.AddPersistentListener(button.onClick, lines[i].act);

            Image slash = MetaUi.Image("Slash", slab.transform, MetaUi.Sprite("pause_slash"), new Vector2(660f, 132f));
            slash.rectTransform.anchoredPosition = new Vector2(30f, 0f);
            slash.enabled = false;
            TMP_Text label = MetaUi.Text("Label", slab.transform, new Vector2(20f, 2f), new Vector2(500f, 84f), 56, TextAlignmentOptions.Left);
            label.color = new Color32(244, 228, 188, 255);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = lines[i].key;

            SerializedProperty it = items.GetArrayElementAtIndex(i);
            it.FindPropertyRelative("labelKey").stringValue = lines[i].key;
            it.FindPropertyRelative("button").objectReferenceValue = button;
            it.FindPropertyRelative("rect").objectReferenceValue = slab.rectTransform;
            it.FindPropertyRelative("slab").objectReferenceValue = slab;
            it.FindPropertyRelative("slash").objectReferenceValue = slash;
            it.FindPropertyRelative("label").objectReferenceValue = label;
            it.FindPropertyRelative("giveUp").boolValue = lines[i].giveUp;
        }

        Image flame = MetaUi.Image("Flame", root, MetaUi.Sprite("pause_flame"), new Vector2(54f, 72f));

        // the run at a glance
        Image card = MetaUi.Image("Run Card", root, MetaUi.Sprite("hell_frame"), new Vector2(760f, 200f));
        card.rectTransform.anchoredPosition = new Vector2(-540f, -410f);
        TMP_Text where = MetaUi.Text("Where", card.transform, new Vector2(0f, 46f), new Vector2(660f, 40f), 28, TextAlignmentOptions.Center);
        where.color = MetaUi.Gold;
        TMP_Text stats = MetaUi.Text("Stats", card.transform, new Vector2(0f, 4f), new Vector2(680f, 36f), 21, TextAlignmentOptions.Center);
        stats.color = MetaUi.Parchment;
        Image icon = MetaUi.Image("Accessory", card.transform, null, new Vector2(44f, 44f));
        icon.rectTransform.anchoredPosition = new Vector2(-200f, -44f);
        icon.preserveAspect = true;
        TMP_Text wear = MetaUi.Text("Wearing", card.transform, new Vector2(40f, -44f), new Vector2(420f, 36f), 21, TextAlignmentOptions.Left);
        wear.color = new Color(0.8f, 0.7f, 0.62f);

        sso.FindProperty("group").objectReferenceValue = group;
        sso.FindProperty("wash").objectReferenceValue = wash;
        sso.FindProperty("halftone").objectReferenceValue = halftone;
        sso.FindProperty("slashBand").objectReferenceValue = slashBand;
        sso.FindProperty("darkBand").objectReferenceValue = darkBand;
        sso.FindProperty("knight").objectReferenceValue = knight;
        sso.FindProperty("banner").objectReferenceValue = banner;
        sso.FindProperty("flame").objectReferenceValue = flame;
        sso.FindProperty("title").objectReferenceValue = plate.rectTransform;
        sso.FindProperty("titleText").objectReferenceValue = titleText;
        sso.FindProperty("card").objectReferenceValue = card.rectTransform;
        sso.FindProperty("cardWhere").objectReferenceValue = where;
        sso.FindProperty("cardStats").objectReferenceValue = stats;
        sso.FindProperty("cardWear").objectReferenceValue = wear;
        sso.FindProperty("cardIcon").objectReferenceValue = icon;
        sso.ApplyModifiedPropertiesWithoutUndo();
        return style;
    }

    // The Settings panel in the same clothes: the obsidian frame, a stone tab column, and the tabs as paper buttons
    // that burn red when open. The pages themselves (paper, dark text) are left as they are.
    internal static void DressSettings(RectTransform settings)
    {
        if (settings == null) return;
        if (settings.TryGetComponent(out Image frame) && MetaUi.Sprite("hell_frame") != null)
        {
            frame.sprite = MetaUi.Sprite("hell_frame");
            frame.type = Image.Type.Sliced;
            frame.color = Color.white;
            EditorUtility.SetDirty(frame); // the main menu's panel is a prefab instance in a scene: unmarked, it reverts
        }
        Transform header = settings.Find("TabHeader");
        if (header != null && header.TryGetComponent(out Image headerImage) && MetaUi.Sprite("altar") != null)
        {
            headerImage.sprite = MetaUi.Sprite("altar");
            headerImage.type = Image.Type.Sliced;
            EditorUtility.SetDirty(headerImage);
        }

        SettingsTabManager tabs = settings.root.GetComponentInChildren<SettingsTabManager>(true);
        if (tabs != null)
        {
            var tso = new SerializedObject(tabs);
            tso.FindProperty("unselectedTabSprite").objectReferenceValue = MetaUi.Sprite("btn_paper");
            tso.FindProperty("previewTabSprite").objectReferenceValue = MetaUi.Sprite("btn_paper_hover");
            tso.FindProperty("activeTabSprite").objectReferenceValue = MetaUi.Sprite("btn_seal_hover"); // bright enough for the tab's dark text
            tso.ApplyModifiedPropertiesWithoutUndo();
            SerializedProperty buttons = tso.FindProperty("tabButtons");
            for (int i = 0; i < buttons.arraySize; i++)
            {
                var b = buttons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                if (b == null || b.image == null) continue;
                b.image.sprite = MetaUi.Sprite("btn_paper");
                b.image.type = Image.Type.Sliced;
                EditorUtility.SetDirty(b.image);
            }
        }
    }
}
