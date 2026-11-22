using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Builds the hell title screen (<see cref="MainMenuStyle"/>) into MainMenu.unity beside the old menu (which stays, is
/// switched off at runtime, and comes back if MenuManager's Hell Menu field is cleared). Tools > Lobby > Cut Title Art
/// takes TitleScreen.png apart into Assets/UI/MainMenu/Title (run it again if the art changes; the outlines it cuts
/// along are below). Tools > Lobby > Build Main Menu rebuilds the menu in place.
/// </summary>
public static class MainMenuBuilder
{
    private const string ScenePath = "Assets/Scenes/MainMenu.unity";
    private const string Art = "Assets/UI/MainMenu/TitleScreen.png";
    private const string Out = "Assets/UI/MainMenu/Title/";
    private const float Tilt = -6f;

    // ---------------------------------------------------------------- cutting the art

    // The part of the picture that has anything in it (pixels of TitleScreen, from its top-left), and some room around it
    // for the cut-out's border. A size the compressor likes.
    private const int X0 = 800, Y0 = 240, W = 1120, H = 880;

    private static readonly Vector2[] Hands1 = P(1318, 668, 1412, 668, 1416, 700, 1412, 742, 1348, 746, 1348, 783, 1298, 783, 1298, 745, 1318, 740);
    private static readonly Vector2[] Hands2 = P(1390, 706, 1470, 703, 1500, 722, 1518, 675, 1574, 675, 1586, 745, 1585, 768, 1520, 776, 1440, 800, 1400, 792, 1386, 750);
    private static readonly Vector2[] ThirdHorn = P(1262, 655, 1318, 655, 1318, 684, 1262, 684);
    private static readonly Vector2[][] Lower =
    {
        P(1262, 952, 1340, 903, 1400, 833, 1440, 795, 1500, 770, 1590, 749, 1650, 752, 1650, 808, 1600, 804, 1465, 828, 1390, 898, 1285, 992, 1250, 1014, 1200, 1000, 1200, 940, 1250, 935), // the strap and the head under it
        P(1200, 850, 1262, 905, 1262, 925, 1294, 925, 1294, 950, 1262, 955, 1200, 950), // left horn, teeth
        P(1284, 905, 1290, 880, 1312, 848, 1323, 858, 1321, 878, 1302, 906),            // right horn
        P(1165, 1015, 1310, 1015, 1310, 1080, 1165, 1080),                               // the hand at the bottom
        P(1360, 935, 1420, 935, 1420, 1003, 1360, 1003), P(1420, 985, 1460, 985, 1460, 1040, 1420, 1040),
    };
    private static readonly Vector2[] DemonLArm = P(1150, 512, 1262, 512, 1262, 560, 1225, 640, 1150, 690);
    private static readonly Vector2[] DemonRArm = P(1655, 500, 1655, 560, 1600, 690, 1562, 690, 1580, 600, 1640, 525);
    // What the shadows hide: the demon on the right is mostly darkness, so the cut-out needs telling where he is.
    private static readonly Vector2[] DemonRBody = P(1590, 390, 1700, 362, 1770, 470, 1800, 540, 1812, 680, 1790, 800, 1760, 930, 1740, 1120, 1420, 1120, 1560, 900, 1560, 690);

    private static readonly string[] Pieces = { "demon_right", "demon_left", "knight", "lower", "hands" };

    private static Vector2[] P(params float[] xy) => Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[i * 2], xy[i * 2 + 1])).ToArray();

    private static bool In(Vector2[] poly, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > y) != (poly[j].y > y) && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
        return inside;
    }

    private static int PieceOf(int x, int y, Color32 c)
    {
        bool red = c.r > c.g * 2 && c.r > c.b * 2;
        bool blue = c.b > c.r + 8;
        bool gold = c.r > c.b * 3 && c.g * 2 > c.r;
        if (In(ThirdHorn, x, y)) return 4;
        if (In(Hands1, x, y) && (red || (y > 742 && x < 1348))) return 4;
        if (In(Hands2, x, y) && (red || (x > 1495 && !gold))) return 4;
        if (Lower.Any(p => In(p, x, y))) return 3;
        if (x < 1160 && !(x > 1150 && y < 500)) return 1;
        if (In(DemonLArm, x, y) && red) return 1;
        if (In(DemonRArm, x, y) && !blue) return 0;
        if (x >= 1580 && !(blue && x < 1645 && y < 640)) return 0;
        return 2;
    }

    [MenuItem("Tools/Lobby/Cut Title Art")]
    public static void CutArt()
    {
        Directory.CreateDirectory(Out);
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(Art));
        Color32[] src = t.GetPixels32();
        int tw = t.width, th = t.height;

        var layers = new Color32[Pieces.Length][];
        for (int i = 0; i < layers.Length; i++) layers[i] = new Color32[W * H];
        var solid = new bool[W * H]; // rows from the top, like the picture's pixels above
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int sx = x + X0, sy = y + Y0;
            if (sx >= tw || sy >= th) continue;
            Color32 c = src[(th - 1 - sy) * tw + sx];
            int bright = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (bright < 9) continue; // the black has a little noise in it
            c.a = (byte)Mathf.Min(255, (bright - 8) * 20);
            layers[PieceOf(sx, sy, c)][(H - 1 - y) * W + x] = c;
            solid[y * W + x] = bright > 16;
        }
        for (int i = 0; i < layers.Length; i++) Save(Pieces[i], layers[i], W, H);

        // The cut-out: everything coloured (bar specks), and the demon in the dark; the gaps between them closed up; then
        // a wobbling border outside that, black with a bone edge. Three wobbles, to flick between.
        var mask = new bool[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int n = 0;
            for (int dy = -3; dy <= 3; dy++)
            for (int dx = -3; dx <= 3; dx++)
                if (x + dx >= 0 && x + dx < W && y + dy >= 0 && y + dy < H && solid[(y + dy) * W + x + dx]) n++;
            mask[y * W + x] = n > 14 || In(DemonRBody, x + X0, y + Y0);
        }
        for (int y = th - Y0; y < H; y++) // it runs off the bottom of the picture
        for (int x = 0; x < W; x++) mask[y * W + x] |= mask[(th - Y0 - 2) * W + x];

        const float close = 46f;
        float[] grown = Distance(mask);
        float[] back = Distance(grown.Select(d => d > close).ToArray());
        bool[] closed = back.Select(d => d > close).ToArray();
        for (int i = 0; i < mask.Length; i++) closed[i] |= mask[i];
        float[] dist = Distance(closed);
        for (int f = 0; f < 3; f++)
        {
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float wobble = 20f * Mathf.PerlinNoise(x * 0.022f + f * 31.7f, y * 0.022f + f * 17.3f) + 4f * Mathf.PerlinNoise(x * 0.05f + f * 9f, y * 0.05f);
                float edge = 12f + wobble - dist[y * W + x];
                float bone = Mathf.Clamp01(7f + edge), ink = Mathf.Clamp01(edge);
                Color c = Color.Lerp(new Color(0.957f, 0.894f, 0.737f), new Color(0.02f, 0.012f, 0.02f), ink);
                c.a = bone;
                px[(H - 1 - y) * W + x] = c;
            }
            Save("matte_" + f, px, W, H);
        }

        // The rays behind him, and the strip of dots that fades the black band into the red.
        const int R = 1024;
        var rays = new Color32[R * R];
        for (int y = 0; y < R; y++)
        for (int x = 0; x < R; x++)
        {
            float a = Mathf.Repeat(Mathf.Atan2(y - R / 2, x - R / 2) / (2f * Mathf.PI) * 18f, 1f);
            float r = Vector2.Distance(new Vector2(x, y), new Vector2(R / 2, R / 2));
            float wedge = Mathf.Clamp01((0.22f - Mathf.Abs(a - 0.5f)) * r * 0.35f); // the same one-pixel edge all the way out
            rays[y * R + x] = new Color32(255, 255, 255, (byte)(255 * wedge));
        }
        Save("rays", rays, R, R);

        const int DW = 512, DH = 32;
        var dots = new Color32[DW * DH];
        for (int y = 0; y < DH; y++)
        for (int x = 0; x < DW; x++)
        {
            float best = -99f;
            for (int row = -1; row <= 2; row++)
            {
                float cy = row * 16f, off = (row & 1) == 0 ? 0f : 16f;
                float cx = Mathf.Round((x - off) / 32f) * 32f + off;
                float radius = Mathf.Lerp(19f, -1f, cx / DW);
                best = Mathf.Max(best, radius - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)));
            }
            dots[y * DW + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(best)));
        }
        Save("dots", dots, DW, DH);

        AssetDatabase.Refresh();
        foreach (string f in Directory.GetFiles(Out, "*.png")) Import(f.Replace('\\', '/'));
        Debug.Log("[MainMenuBuilder] cut the title art into " + Out);
    }

    // Distance from every pixel to the nearest one in the set (two passes over rows then columns, Felzenszwalb's).
    private static float[] Distance(bool[] set)
    {
        const float far = 1e8f;
        var d = new float[W * H];
        for (int i = 0; i < d.Length; i++) d[i] = set[i] ? 0f : far;
        var f = new float[Mathf.Max(W, H)];
        void Pass(int n, System.Func<int, int> at)
        {
            for (int q = 0; q < n; q++) f[q] = d[at(q)];
            var v = new int[n];
            var z = new float[n + 1];
            int k = 0;
            z[0] = -far; z[1] = far;
            for (int q = 1; q < n; q++)
            {
                float s;
                while (true)
                {
                    int p = v[k];
                    s = (f[q] + (float)q * q - (f[p] + (float)p * p)) / (2f * (q - p));
                    if (s > z[k] || k == 0) break;
                    k--;
                }
                if (s <= z[k]) { v[0] = q; k = 0; z[0] = -far; z[1] = far; continue; }
                v[++k] = q; z[k] = s; z[k + 1] = far;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                d[at(q)] = (q - v[k]) * (float)(q - v[k]) + f[v[k]];
            }
        }
        for (int x = 0; x < W; x++) { int c = x; Pass(H, q => q * W + c); }
        for (int y = 0; y < H; y++) { int r = y * W; Pass(W, q => r + q); }
        for (int i = 0; i < d.Length; i++) d[i] = Mathf.Sqrt(d[i]);
        return d;
    }

    private static void Save(string name, Color32[] px, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels32(px);
        File.WriteAllBytes(Out + name + ".png", t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    private static void Import(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.wrapMode = path.EndsWith("dots.png") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect; // tiling needs it
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }

    private static Sprite Piece(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Out + name + ".png");

    // ---------------------------------------------------------------- building the menu

    [MenuItem("Tools/Lobby/Build Main Menu")]
    public static void Build()
    {
        if (Piece("knight") == null) CutArt();
        var scene = EditorSceneManager.OpenScene(ScenePath);
        MainMenuManager menu = Object.FindAnyObjectByType<MainMenuManager>(FindObjectsInactive.Include);
        Transform canvas = menu.GetComponentInParent<Canvas>(true).rootCanvas.transform;

        Transform old = canvas.Find("HellTitle");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        RectTransform root = MetaUi.Rect("HellTitle", canvas, Vector2.zero);
        MetaUi.Stretch(root);
        // over the old menu, under Settings (which opens over the art) and the fade
        root.SetSiblingIndex(menu.settingsPanel.transform.GetSiblingIndex());

        var style = root.gameObject.AddComponent<MainMenuStyle>();
        var so = new SerializedObject(style);
        Field(root, so);
        TheArt(root, so, canvas);
        Column(root, so, menu);
        Top(root, so);
        so.ApplyModifiedPropertiesWithoutUndo();

        menu.hellMenu = style;
        menu.oldLook = new[] { canvas.Find("BackGround").gameObject, canvas.Find("Logo").gameObject };
        EditorUtility.SetDirty(menu);
        PauseMenuBuilder.DressSettings((RectTransform)menu.settingsPanel.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[MainMenuBuilder] built the hell title screen into " + ScenePath);
    }

    private static Image Pic(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, Color color, float angle = 0f)
    {
        Image i = MetaUi.Image(name, parent, sprite, size);
        i.rectTransform.anchoredPosition = pos;
        i.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
        i.color = color;
        return i;
    }

    private static void Anchor(RectTransform rt, float x, float y) => rt.anchorMin = rt.anchorMax = new Vector2(x, y);

    private static void Field(RectTransform root, SerializedObject so)
    {
        Image red = Pic("Red", root, null, Vector2.zero, Vector2.zero, new Color(0.50f, 0.035f, 0.055f));
        MetaUi.Stretch(red.rectTransform);
        red.raycastTarget = true; // the old menu behind can't be clicked

        Image rays = Pic("Rays", root, Piece("rays"), new Vector2(-505f, 120f), new Vector2(3000f, 3000f), new Color(0.78f, 0.1f, 0.08f, 0.75f));
        Anchor(rays.rectTransform, 1f, 0.5f);

        // the name of the game, running the other way, huge and nearly the colour of the field
        RectTransform run = MetaUi.Rect("Running Type", root, new Vector2(3400f, 300f));
        Anchor(run, 1f, 0.5f);
        run.anchoredPosition = new Vector2(-560f, 330f);
        run.localEulerAngles = new Vector3(0f, 0f, 12f);
        TMP_Text type = MetaUi.Text("Type", run, Vector2.zero, new Vector2(3400f, 300f), 250, TextAlignmentOptions.Left);
        type.textWrappingMode = TextWrappingModes.NoWrap;
        type.color = new Color(0.31f, 0.012f, 0.035f, 0.85f);
        type.text = "HELLBENT  HELLBENT  HELLBENT";

        // the black band the choices stand on, its edge breaking up into dots, with two cuts along it
        RectTransform band = MetaUi.Rect("Band", root, new Vector2(1700f, 2200f));
        Anchor(band, 0f, 0.5f);
        band.anchoredPosition = new Vector2(60f, 0f);
        band.localEulerAngles = new Vector3(0f, 0f, -12f);
        Pic("Black", band, null, Vector2.zero, new Vector2(1700f, 2200f), new Color(0.045f, 0.028f, 0.05f));
        Image dots = Pic("Dots", band, Piece("dots"), new Vector2(850f + 256f, 0f), new Vector2(512f, 2300f), new Color(0.045f, 0.028f, 0.05f));
        dots.type = Image.Type.Tiled;
        Pic("Cut Red", band, null, new Vector2(806f, 0f), new Vector2(26f, 2200f), new Color(0.84f, 0.17f, 0.12f));
        Pic("Cut Bone", band, null, new Vector2(778f, 0f), new Vector2(7f, 2200f), new Color(0.957f, 0.894f, 0.737f));

        TMP_Text ghost = MetaUi.Text("Ghost", root, new Vector2(700f, -170f), new Vector2(1600f, 360f), 250, TextAlignmentOptions.Left);
        Anchor(ghost.rectTransform, 0f, 0.5f);
        ghost.rectTransform.localEulerAngles = new Vector3(0f, 0f, Tilt);
        ghost.textWrappingMode = TextWrappingModes.NoWrap;
        ghost.color = new Color(0.24f, 0.03f, 0.06f, 0.75f);

        so.FindProperty("rays").objectReferenceValue = rays.rectTransform;
        so.FindProperty("halftone").objectReferenceValue = dots.rectTransform;
        so.FindProperty("band").objectReferenceValue = band;
        so.FindProperty("typeRun").objectReferenceValue = run;
        so.FindProperty("typeText").objectReferenceValue = type;
        so.FindProperty("ghost").objectReferenceValue = ghost;
    }

    private static void TheArt(RectTransform root, SerializedObject so, Transform canvas)
    {
        // where the piece of picture sat on the 1920×1080 screen, a little bigger and lower, so its bottom edge stays off it
        RectTransform art = MetaUi.Rect("Art", root, new Vector2(W, H));
        Anchor(art, 1f, 0.5f);
        art.anchoredPosition = new Vector2(X0 + W / 2f - 1920f, 540f - (Y0 + H / 2f) - 10f);
        art.localScale = Vector3.one * 1.08f;

        Image matte = Pic("Cut-out", art, Piece("matte_0"), Vector2.zero, new Vector2(W, H), Color.white);
        SerializedProperty frames = so.FindProperty("matteFrames");
        frames.arraySize = 3;
        for (int i = 0; i < 3; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = Piece("matte_" + i);

        // piece, sway, tug, where it comes in from, turn, depth, phase
        (string name, Vector2 sway, Vector2 tug, Vector2 from, float turn, float depth, float phase)[] pieces =
        {
            ("demon_right", new Vector2(2.5f, 1.5f), new Vector2(16f, 5f), new Vector2(700f, 0f), 0.25f, 4f, 2.1f),
            ("demon_left", new Vector2(-2.5f, 1f), new Vector2(-16f, 3f), new Vector2(-260f, -700f), -0.25f, 7f, 0.6f),
            ("knight", new Vector2(0.6f, 2.6f), new Vector2(4f, 12f), new Vector2(0f, -900f), 0.15f, 5f, 0f),
            ("lower", new Vector2(1.5f, 2f), new Vector2(-6f, -13f), new Vector2(200f, -800f), 0.3f, 9f, 3.4f),
            ("hands", new Vector2(0.8f, 1.4f), new Vector2(0f, -11f), new Vector2(500f, -500f), 0.2f, 8f, 1.4f),
        };
        SerializedProperty list = so.FindProperty("layers");
        list.arraySize = pieces.Length + 1;
        Set(list.GetArrayElementAtIndex(0), matte.rectTransform, Vector2.zero, Vector2.zero, new Vector2(300f, -1000f), 0f, 3f, 0f);
        RectTransform knight = null;
        for (int i = 0; i < pieces.Length; i++)
        {
            Image img = Pic(pieces[i].name, art, Piece(pieces[i].name), Vector2.zero, new Vector2(W, H), Color.white);
            if (pieces[i].name == "knight") knight = img.rectTransform;
            Set(list.GetArrayElementAtIndex(i + 1), img.rectTransform, pieces[i].sway, pieces[i].tug, pieces[i].from, pieces[i].turn, pieces[i].depth, pieces[i].phase);
        }

        // his eyes: the old menu's, copied where they were
        SerializedProperty eyes = so.FindProperty("eyes");
        eyes.arraySize = 0;
        foreach (Transform eye in canvas.Find("BackGround"))
        {
            var copy = (RectTransform)Object.Instantiate(eye, knight);
            copy.name = eye.name;
            copy.anchorMin = copy.anchorMax = new Vector2(0.5f, 0.5f);
            copy.anchoredPosition = ((RectTransform)eye).anchoredPosition - new Vector2(X0 + W / 2f - 960f, 540f - (Y0 + H / 2f));
            eyes.arraySize++;
            eyes.GetArrayElementAtIndex(eyes.arraySize - 1).objectReferenceValue = copy;
        }
        so.FindProperty("art").objectReferenceValue = art;
        so.FindProperty("matte").objectReferenceValue = matte;
    }

    private static void Set(SerializedProperty p, RectTransform rect, Vector2 sway, Vector2 tug, Vector2 from, float turn, float depth, float phase)
    {
        p.FindPropertyRelative("rect").objectReferenceValue = rect;
        p.FindPropertyRelative("sway").vector2Value = sway;
        p.FindPropertyRelative("tug").vector2Value = tug;
        p.FindPropertyRelative("enterFrom").vector2Value = from;
        p.FindPropertyRelative("turn").floatValue = turn;
        p.FindPropertyRelative("depth").floatValue = depth;
        p.FindPropertyRelative("phase").floatValue = phase;
    }

    private static void Column(RectTransform root, SerializedObject so, MainMenuManager menu)
    {
        RectTransform column = MetaUi.Rect("Column", root, Vector2.zero);
        MetaUi.Stretch(column);

        var logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/MainMenu/Library_Logo.png");
        Image logo = Pic("Logo", column, logoSprite, new Vector2(490f, 340f), new Vector2(930f, 560f), Color.white, 3f);
        logo.preserveAspect = true;
        Anchor(logo.rectTransform, 0f, 0.5f);

        (string key, UnityAction act, bool withGame)[] lines =
        {
            ("Meta_Title_Continue", menu.OnPlayClicked, true),
            ("Meta_Title_NewGame", menu.OnNewRunClicked, false),
            ("Meta_Pause_Settings", menu.OnSettingsClicked, false),
            ("Meta_Title_Tutorial", menu.OnTutorialClicked, false),
            ("Meta_Pause_Quit", menu.OnQuitClicked, false),
        };
        SerializedProperty items = so.FindProperty("items");
        items.arraySize = lines.Length;
        for (int i = 0; i < lines.Length; i++)
        {
            Image slab = Pic(lines[i].key.Substring(lines[i].key.LastIndexOf('_') + 1), column, MetaUi.Sprite("pause_slab"), new Vector2(410f + i * 30f, 122f - i * 95f), new Vector2(560f, 82f), Color.white, Tilt);
            Anchor(slab.rectTransform, 0f, 0.5f);
            slab.raycastTarget = true;
            var button = slab.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // the style draws the states
            button.targetGraphic = slab;
            UnityEventTools.AddPersistentListener(button.onClick, lines[i].act);

            Image slash = Pic("Slash", slab.transform, MetaUi.Sprite("pause_slash"), new Vector2(30f, 0f), new Vector2(660f, 124f), Color.white);
            slash.enabled = false;
            TMP_Text label = MetaUi.Text("Label", slab.transform, new Vector2(20f, 2f), new Vector2(500f, 80f), 54, TextAlignmentOptions.Left);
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
            it.FindPropertyRelative("onlyWithGame").boolValue = lines[i].withGame;
        }

        Image flame = Pic("Flame", column, MetaUi.Sprite("pause_flame"), new Vector2(-400f, 0f), new Vector2(54f, 72f), Color.white);

        // what Continue goes back to
        Image card = Pic("Card", column, MetaUi.Sprite("hell_frame"), new Vector2(420f, -402f), new Vector2(660f, 138f), Color.white);
        Anchor(card.rectTransform, 0f, 0.5f);
        TMP_Text where = MetaUi.Text("Where", card.transform, new Vector2(0f, 20f), new Vector2(590f, 40f), 27, TextAlignmentOptions.Center);
        where.color = MetaUi.Gold;
        TMP_Text stats = MetaUi.Text("Stats", card.transform, new Vector2(0f, -20f), new Vector2(600f, 34f), 20, TextAlignmentOptions.Center);
        stats.color = MetaUi.Parchment;
        foreach (TMP_Text t in new[] { where, stats }) // German runs long
        {
            t.enableAutoSizing = true;
            t.fontSizeMin = 12f;
            t.fontSizeMax = t.fontSize;
            t.textWrappingMode = TextWrappingModes.NoWrap;
        }

        so.FindProperty("column").objectReferenceValue = column.gameObject;
        so.FindProperty("logo").objectReferenceValue = logo.rectTransform;
        so.FindProperty("flame").objectReferenceValue = flame;
        so.FindProperty("card").objectReferenceValue = card.rectTransform;
        so.FindProperty("cardWhere").objectReferenceValue = where;
        so.FindProperty("cardStats").objectReferenceValue = stats;
    }

    private static void Top(RectTransform root, SerializedObject so)
    {
        RectTransform embers = MetaUi.Rect("Embers", root, Vector2.zero);

        Image ticker = Pic("Ticker", root, null, new Vector2(0f, 34f), new Vector2(2600f, 46f), new Color(0.957f, 0.894f, 0.737f), -1.2f);
        Anchor(ticker.rectTransform, 0.5f, 0f);
        TMP_Text words = MetaUi.Text("Words", ticker.transform, Vector2.zero, new Vector2(2600f, 46f), 26, TextAlignmentOptions.Left);
        words.textWrappingMode = TextWrappingModes.NoWrap;
        words.color = new Color32(12, 7, 16, 255);

        Image flash = Pic("Flash", root, null, Vector2.zero, Vector2.zero, Color.clear);
        MetaUi.Stretch(flash.rectTransform);

        // the way out: six slanted bars, each a red edge running ahead of black
        RectTransform wipe = MetaUi.Rect("Wipe", root, Vector2.zero);
        SerializedProperty bars = so.FindProperty("wipeBars");
        bars.arraySize = 6;
        for (int i = 0; i < 6; i++)
        {
            Image bar = Pic("Bar " + i, wipe, null, new Vector2(-1500f, 720f - i * 290f), new Vector2(3100f, 300f), new Color(0.84f, 0.17f, 0.12f), 8f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            bar.rectTransform.localScale = new Vector3(0f, 1f, 1f);
            Image black = Pic("Black", bar.transform, null, new Vector2(-30f, 0f), new Vector2(3100f, 302f), Color.black);
            black.rectTransform.anchorMin = Vector2.zero;
            black.rectTransform.anchorMax = Vector2.one;
            black.rectTransform.offsetMin = new Vector2(0f, -1f);
            black.rectTransform.offsetMax = new Vector2(-60f, 1f);
            bars.GetArrayElementAtIndex(i).objectReferenceValue = bar.rectTransform;
        }

        so.FindProperty("emberRoot").objectReferenceValue = embers;
        so.FindProperty("ticker").objectReferenceValue = ticker.rectTransform;
        so.FindProperty("tickerText").objectReferenceValue = words;
        so.FindProperty("flash").objectReferenceValue = flash;
    }
}
