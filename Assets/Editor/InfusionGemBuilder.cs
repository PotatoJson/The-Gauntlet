using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.UI;

/// <summary>
/// The five infusion gems (Tools > Gems > Build Infusions): icon, data, prefab, a place in the lists that save and load
/// gems, and their words in English, German, Japanese and Chinese (Korean is in KoreanLocalization). Safe to run again.
/// They're normal (stat) gems: everything but the icon and the words is copied from the Health gem.
/// </summary>
public static class InfusionGemBuilder
{
    private const string PrefabFolder = "Assets/Gem Upgrades/Gem Prefab/";
    private const string DataFolder = "Assets/ScriptableObjects/Infusions/";

    private class Kind
    {
        public ElementType Element;
        public string[] Words;   // the element, as each language's lines want it: en, de, ja, zh-Hans
        public string[] Shades;  // light to dark
    }

    private static readonly string[] Codes = { "en", "de", "ja", "zh-Hans" };
    private static readonly string[] Names = { "{0} Infusion", "{0}-Infusion", "{0}の付与石", "{0}灌注石" };
    private static readonly string[] Texts =
    {
        "One to a Guard or Swift gauntlet: gives that hand {0}. Swift: two jabs build it up as much as one punch. Guard: punches carry it, and a parry builds it up on everything near. A higher tier makes its reactions stronger.",
        "Einer je Wehr- oder Flinkstulpe: gibt dieser Hand das Element {0}. Flink: Zwei Jabs bauen es auf wie ein Schlag. Wehr: Schläge tragen es, und eine Parade baut es bei allem in der Nähe auf. Höhere Stufen verstärken die Reaktionen.",
        "守りか疾速の篭手に一つだけ装着でき、その手に{0}の力を与える。疾速：ジャブ2回で拳1回分たまる。守り：拳に属性が宿り、パリィで周囲すべてにたまる。段階が高いほど反応が強い。",
        "守护或迅捷护手各限一颗，使该手获得{0}之力。迅捷：两记刺拳的积累等同一拳。守护：拳击附带元素，招架时为周围所有敌人积累元素。等级越高，反应越强。",
    };

    private static readonly Kind[] Kinds =
    {
        new Kind { Element = ElementType.Fire, Words = new[] { "Fire", "Feuer", "炎", "火焰" }, Shades = new[] { "FFE79A", "FFA23C", "EE5426", "A3241A" } },
        new Kind { Element = ElementType.Ice, Words = new[] { "Ice", "Eis", "氷", "冰霜" }, Shades = new[] { "EDFCFF", "A6E6FF", "58B2EE", "2C68C2" } },
        new Kind { Element = ElementType.Lightning, Words = new[] { "Lightning", "Blitz", "雷", "雷电" }, Shades = new[] { "FFFBD2", "FFE663", "EDB424", "A8740F" } },
        new Kind { Element = ElementType.Wind, Words = new[] { "Wind", "Wind", "風", "疾风" }, Shades = new[] { "EAFFF3", "ABF4CF", "5ACB9E", "2B8570" } },
        new Kind { Element = ElementType.Earth, Words = new[] { "Earth", "Erde", "大地", "大地" }, Shades = new[] { "F4E1B4", "D2A868", "9A6E3C", "5E3F24" } },
    };

    [MenuItem("Tools/Gems/Build Infusions")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(DataFolder.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Infusions");
        var made = new List<GameObject>();
        foreach (Kind kind in Kinds) made.Add(BuildOne(kind));
        foreach (string list in new[] { "Assets/Prefabs/Backpack.prefab", "Assets/Prefabs/Level Design/Backpack.prefab" }) Register(list, made);
        AssetDatabase.SaveAssets();
        Debug.Log($"[InfusionGemBuilder] built {made.Count} gems");
    }

    private static GameObject BuildOne(Kind kind)
    {
        string id = kind.Element + "Infusion";
        Sprite icon = Icon(kind, PrefabFolder + id + "Gem_Icon.png");

        string dataPath = DataFolder + id + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<StatGemData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<StatGemData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }
        data.name = id;
        data.gemType = GemType.Stat;
        data.GemTier = 1;
        data.Name = string.Format(Names[0], kind.Words[0]);
        data.Description = string.Format(Texts[0], kind.Words[0]);
        data.Icon = icon;
        data.Infusion = kind.Element;
        EditorUtility.SetDirty(data);

        string nameKey = data.Name + " Gem", textKey = data.Name + " Description";
        Words(nameKey, textKey, kind);

        string path = PrefabFolder + id + "Gem.prefab";
        if (!File.Exists(path)) AssetDatabase.CopyAsset(PrefabFolder + "HealthGem.prefab", path);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        root.name = id + "Gem";
        root.GetComponent<Image>().sprite = icon;
        var gem = root.GetComponent<DraggableGem>();
        gem.LinkedGemData = data;
        gem.gemIcon = icon;
        gem.gemName = new LocalizedString(GemTierInfo.TableName, nameKey);
        gem.gemDescription = new LocalizedString(GemTierInfo.TableName, textKey);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void Register(string path, List<GameObject> gems)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        List<GameObject> list = root.GetComponentInChildren<PersistentEquipment>(true).masterGemDatabase;
        foreach (GameObject gem in gems) if (!list.Contains(gem)) list.Add(gem);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void Words(string nameKey, string textKey, Kind kind)
    {
        StringTableCollection col = LocalizationEditorSettings.GetStringTableCollection(GemTierInfo.TableName);
        for (int i = 0; i < Codes.Length; i++)
        {
            var table = (StringTable)col.GetTable(Codes[i]);
            Set(table, nameKey, string.Format(Names[i], kind.Words[i]));
            Set(table, textKey, string.Format(Texts[i], kind.Words[i]));
            EditorUtility.SetDirty(table);
        }
        EditorUtility.SetDirty(col.SharedData);
    }

    private static void Set(StringTable table, string key, string value)
    {
        StringTableEntry e = table.GetEntry(key) ?? table.AddEntry(key, value);
        e.Value = value;
    }

    // ---------------- The icon: a drop, cut into facets, with the element's sign in it (20 x 30, the shape of the other stat gems)
    private const int W = 20, H = 30;

    private static Sprite Icon(Kind kind, string path)
    {
        var shades = new Color32[4];
        for (int i = 0; i < 4; i++) { ColorUtility.TryParseHtmlString("#" + kind.Shades[i], out Color c); shades[i] = c; }
        var black = new Color32(0, 0, 0, 255);

        var inside = new bool[W, H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                inside[x, y] = Inside(x, y);

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                bool body = inside[x, y], rim = false, edge = false;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    bool n = nx >= 0 && ny >= 0 && nx < W && ny < H && inside[nx, ny];
                    rim |= n;
                    edge |= !n;
                }
                Color32 c = body ? edge ? shades[1] : Facet(x, y, shades) : rim ? black : new Color32(0, 0, 0, 0);
                tex.SetPixel(x, H - 1 - y, c);
            }
        }
        // The sign, dark behind and light in front.
        string[] sign = ElementSigns.Rows(kind.Element);
        for (int pass = 0; pass < 2; pass++)
            for (int ey = 0; ey < 9; ey++)
                for (int ex = 0; ex < 9; ex++)
                {
                    if (sign[ey][ex] != '#') continue;
                    int x = 5 + ex, y = 15 + ey;
                    if (pass == 1) tex.SetPixel(x, H - 1 - y, Color.white);
                    else
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                                tex.SetPixel(x + ox, H - 1 - (y + oy), shades[3]);
                }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var import = (TextureImporter)AssetImporter.GetAtPath(path);
        EditorUtility.CopySerialized(AssetImporter.GetAtPath(PrefabFolder + "AttunementGem_Icon.png"), import);
        import.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static bool Inside(int x, int y)
    {
        float dx = Mathf.Abs(x - 9.5f), dy = y - 19f;
        if (y >= 14) return dx * dx / (9.2f * 9.2f) + dy * dy / (9.6f * 9.6f) <= 1f;
        return y >= 1 && dx <= 0.4f + (y - 1) * 0.58f; // up to the tip
    }

    // Eight flat cuts round a table, lit from the top left.
    private static Color32 Facet(int x, int y, Color32[] shades)
    {
        float dx = x - 9.5f, dy = y - 19f;
        if (dx * dx + dy * dy < 36f) return shades[1];
        float angle = Mathf.Round(Mathf.Atan2(dy, dx) / (Mathf.PI / 4f) - 0.5f) + 0.5f;
        float lit = Mathf.Cos(angle * Mathf.PI / 4f - Mathf.Atan2(-0.8f, -0.6f));
        return lit > 0.6f ? shades[0] : lit > 0f ? shades[1] : lit > -0.6f ? shades[2] : shades[3];
    }
}
