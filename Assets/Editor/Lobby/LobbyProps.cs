using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The Library's props, made in code: bookshelves, book piles, the Scribe's lectern and tome, candles, the hellgate,
/// the Binder's stall, the two NPCs, a floating book, the round floor over the lava, and a few hellish odds and ends.
/// Tools > Lobby > Build Props writes meshes, materials and prefabs under Assets/Models/Lobby and Assets/Prefabs/Lobby.
/// </summary>
public static class LobbyProps
{
    public const string MeshDir = "Assets/Models/Lobby/Meshes";
    public const string MatDir = "Assets/Models/Lobby/Materials";
    public const string PrefabDir = "Assets/Prefabs/Lobby";

    // name -> (colour, emission strength)
    private static readonly Dictionary<string, (Color c, float glow)> Palette = new Dictionary<string, (Color, float)>
    {
        { "WoodDark", (new Color(0.16f, 0.08f, 0.05f), 0) }, { "Wood", (new Color(0.36f, 0.19f, 0.09f), 0) },
        { "Gold", (new Color(0.95f, 0.68f, 0.22f), 0.15f) },
        { "BookRed", (new Color(0.55f, 0.07f, 0.06f), 0) }, { "BookGreen", (new Color(0.12f, 0.30f, 0.16f), 0) },
        { "BookBlue", (new Color(0.10f, 0.16f, 0.40f), 0) }, { "BookBrown", (new Color(0.42f, 0.23f, 0.10f), 0) },
        { "BookPurple", (new Color(0.30f, 0.10f, 0.40f), 0) }, { "BookBlack", (new Color(0.08f, 0.06f, 0.09f), 0) },
        { "Paper", (new Color(0.93f, 0.86f, 0.68f), 0) }, { "Ink", (new Color(0.08f, 0.03f, 0.10f), 0) },
        { "Bone", (new Color(0.86f, 0.80f, 0.66f), 0) }, { "Obsidian", (new Color(0.09f, 0.06f, 0.10f), 0) },
        { "Stone", (new Color(0.24f, 0.19f, 0.20f), 0) }, { "StoneDark", (new Color(0.12f, 0.09f, 0.10f), 0) },
        { "Lava", (new Color(1f, 0.32f, 0.05f), 3.2f) }, { "Glow", (new Color(1f, 0.55f, 0.15f), 4f) },
        { "Wax", (new Color(0.92f, 0.85f, 0.70f), 0) }, { "Robe", (new Color(0.32f, 0.05f, 0.07f), 0) },
        { "RobeDark", (new Color(0.14f, 0.03f, 0.05f), 0) }, { "Void", (new Color(0.01f, 0f, 0.02f), 0) },
        { "Quill", (new Color(0.96f, 0.94f, 0.89f), 0) }, { "DemonSkin", (new Color(0.62f, 0.13f, 0.10f), 0) },
        { "Leather", (new Color(0.28f, 0.16f, 0.10f), 0) }, { "Velvet", (new Color(0.36f, 0.04f, 0.12f), 0) },
        { "Iron", (new Color(0.20f, 0.20f, 0.22f), 0) }, { "Rune", (new Color(0.75f, 0.25f, 1f), 2f) },
        { "Glass", (new Color(0.55f, 0.9f, 1f), 1.2f) }, { "SoulInk", (new Color(0.62f, 0.22f, 1f), 2.5f) }, { "LampGlass", (new Color(1f, 0.6f, 0.25f), 2.2f) },
    };

    private static readonly string[] BookMats = { "BookRed", "BookGreen", "BookBlue", "BookBrown", "BookPurple", "BookBlack", "BookRed", "BookBrown" };

    [MenuItem("Tools/Lobby/Build Props")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(MeshDir);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(PrefabDir);
        AssetDatabase.Refresh();

        Save("Bookshelf", Bookshelf(), collider: true);
        Save("BookPile", BookPile(), collider: true);
        Save("Lectern", Lectern(), collider: true);
        Save("Candles", Candles());
        Save("Hellgate", Hellgate(), collider: true);
        Save("Bindery", Bindery(), collider: true);
        Save("Scribe", Scribe());
        Save("Binder", Binder());
        Save("FloatingBook", FloatingBook());
        Save("Floor", Floor(), collider: true);
        Save("Island", Island());
        Save("BrokenPillar", BrokenPillar(), collider: true);
        Save("BonePile", BonePile());
        Save("Lantern", Lantern());
        Save("Chain", Chain());
        Save("Cauldron", Cauldron(), collider: true);
        SaveModel("Pedestal", "Compendium_Pedestal", collider: true); // modelled in Blender: Art/Meta/Compendium.blend
        SaveModel("BigTome", "Compendium_BigTome");
        Save("Peddler", Peddler(), collider: true);
        AssetDatabase.SaveAssets();
        Debug.Log("[LobbyProps] built");
    }

    // ------------------------------------------------------------------ saving

    public static Material Mat(string name)
    {
        string path = $"{MatDir}/L_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        (Color c, float glow) = Palette.TryGetValue(name, out var p) ? p : (Color.magenta, 0f);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", name == "Glass" || name == "Obsidian" || name == "Gold" ? 0.6f : 0.15f);
        m.SetFloat("_Metallic", name == "Gold" || name == "Iron" ? 0.7f : 0f);
        if (glow > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", c * glow);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // A prop modelled in Blender (Assets/Models/Lobby/<model>.fbx): its mesh, with each material slot swapped for the
    // lobby material of the same name, saved as a prefab like the procedural ones.
    private static void SaveModel(string name, string model, bool collider = false)
    {
        string path = $"Assets/Models/Lobby/{model}.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard || importer.importAnimation)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<MeshRenderer>();
        Mesh mesh = source.GetComponent<MeshFilter>().sharedMesh;

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials =
            System.Array.ConvertAll(source.sharedMaterials, m => Mat(m.name.Split('.')[0]));
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
    }

    private static void Save(string name, MeshKit kit, bool collider = false)
    {
        Mesh mesh = kit.Build(name, out string[] mats);
        string meshPath = $"{MeshDir}/{name}.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (old != null) { EditorUtility.CopySerialized(mesh, old); mesh = old; }
        else AssetDatabase.CreateAsset(mesh, meshPath);

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var list = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++) list[i] = Mat(mats[i]);
        mr.sharedMaterials = list;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
    }

    // ------------------------------------------------------------------ props

    // One wall section of shelving, 4 m wide and 7 m tall, its back on z = 0 and facing -z.
    private static MeshKit Bookshelf()
    {
        var k = new MeshKit();
        const float w = 4f, h = 7f, d = 0.75f;
        k.Box(new Vector3(0, h / 2, 0.05f), new Vector3(w, h, 0.1f), "WoodDark");                // back
        k.Box(new Vector3(-w / 2, h / 2, -d / 2), new Vector3(0.18f, h, d), "Wood");               // sides
        k.Box(new Vector3(w / 2, h / 2, -d / 2), new Vector3(0.18f, h, d), "Wood");
        k.Box(new Vector3(0, h + 0.15f, -d / 2), new Vector3(w + 0.4f, 0.3f, d + 0.2f), "Wood");     // crown
        k.Box(new Vector3(0, h + 0.36f, -d / 2), new Vector3(w + 0.1f, 0.12f, d), "Gold");
        for (int i = -1; i <= 1; i++) k.Horn(new Vector3(i * 1.5f, h + 0.4f, -d / 2), new Vector3(-10, 0, i * 12), 0.9f, 0.12f, -50f, "Bone");

        int shelves = 6;
        float gap = (h - 0.4f) / shelves;
        for (int s = 0; s <= shelves; s++)
        {
            float y = 0.2f + s * gap;
            k.Box(new Vector3(0, y, -d / 2), new Vector3(w, 0.08f, d), "Wood");
            k.Box(new Vector3(0, y + 0.02f, -d - 0.01f), new Vector3(w, 0.05f, 0.03f), "Gold");
            if (s == shelves) break;

            float x = -w / 2 + 0.15f;
            while (x < w / 2 - 0.2f)
            {
                if (k.Rng.NextDouble() < 0.025) { Skull(k, new Vector3(x + 0.2f, y + 0.04f, -d * 0.55f), 0.16f); x += 0.42f; continue; }
                if (k.Rng.NextDouble() < 0.05) { x += k.R(0.2f, 0.4f); continue; } // a gap
                float bw = k.R(0.07f, 0.16f), bh = gap * k.R(0.55f, 0.88f), bd = d * k.R(0.6f, 0.85f);
                string m = BookMats[k.RI(0, BookMats.Length)];
                bool lean = k.Rng.NextDouble() < 0.08;
                Vector3 c = new Vector3(x + bw / 2, y + 0.04f + bh / 2, -d + bd / 2 + 0.05f);
                Vector3 rot = lean ? new Vector3(0, 0, -14) : Vector3.zero;
                if (lean) c.x += bh * 0.12f;
                k.Box(c, new Vector3(bw, bh, bd), m, rot);
                if (k.Rng.NextDouble() < 0.55)
                    k.Box(c + new Vector3(0, bh * 0.28f, -bd / 2 - 0.003f), new Vector3(bw * 0.9f, 0.03f, 0.01f), "Gold", rot);
                x += bw + (lean ? 0.12f : 0.005f);
            }
        }
        return k;
    }

    private static void Skull(MeshKit k, Vector3 at, float r)
    {
        k.Sphere(at + Vector3.up * r, r, "Bone", 7, 5, new Vector3(1f, 0.9f, 1.05f));
        k.Box(at + new Vector3(0, r * 0.35f, -r * 0.55f), new Vector3(r * 1.1f, r * 0.55f, r * 0.7f), "Bone");
        k.Sphere(at + new Vector3(-r * 0.38f, r * 1.05f, -r * 0.82f), r * 0.24f, "Void", 6, 4);
        k.Sphere(at + new Vector3(r * 0.38f, r * 1.05f, -r * 0.82f), r * 0.24f, "Void", 6, 4);
    }

    private static void Book(MeshKit k, Vector3 c, Vector3 size, float yaw, string cover)
    {
        k.Push(c, new Vector3(0, yaw, 0));
        k.Box(Vector3.zero, size, cover);
        k.Box(new Vector3(0.02f, 0, 0), new Vector3(size.x - 0.06f, size.y * 0.8f, size.z + 0.01f), "Paper");
        k.Box(new Vector3(-size.x / 2 - 0.005f, 0, 0), new Vector3(0.02f, size.y * 1.02f, size.z * 0.9f), "Gold");
        k.Pop();
    }

    private static MeshKit BookPile()
    {
        var k = new MeshKit { Rng = new System.Random(3) };
        float y = 0f;
        for (int i = 0; i < 7; i++)
        {
            Vector3 size = new Vector3(k.R(0.7f, 1.1f), k.R(0.14f, 0.24f), k.R(0.5f, 0.8f));
            Book(k, new Vector3(k.R(-0.1f, 0.1f), y + size.y / 2, k.R(-0.1f, 0.1f)), size, k.R(-35, 35), BookMats[k.RI(0, BookMats.Length)]);
            y += size.y;
        }
        k.Cyl(new Vector3(0.1f, y, 0), 0.07f, 0.07f, 0.25f, "Wax", 6);
        k.Box(new Vector3(0.1f, y + 0.27f, 0), new Vector3(0.012f, 0.04f, 0.012f), "Ink");
        return k;
    }

    // The Scribe's desk: a stone lectern under a huge open tome, an inkwell with a quill.
    private static MeshKit Lectern()
    {
        var k = new MeshKit { Rng = new System.Random(11) };
        k.Cyl(Vector3.zero, 0.75f, 0.6f, 0.25f, "StoneDark", 8);
        k.Cyl(new Vector3(0, 0.25f, 0), 0.32f, 0.22f, 0.95f, "Stone", 8);
        k.Cyl(new Vector3(0, 1.2f, 0), 0.25f, 0.45f, 0.15f, "Stone", 8);
        k.Push(new Vector3(0, 1.42f, 0), new Vector3(-22, 0, 0));
        k.Box(Vector3.zero, new Vector3(1.5f, 0.08f, 1.0f), "WoodDark");
        // the tome, open: two page blocks in a shallow V, a red cover, a ribbon
        k.Box(new Vector3(0, 0.06f, 0), new Vector3(1.7f, 0.05f, 1.12f), "BookRed");
        k.Box(new Vector3(-0.41f, 0.14f, 0), new Vector3(0.8f, 0.12f, 1.02f), "Paper", new Vector3(0, 0, 6));
        k.Box(new Vector3(0.41f, 0.14f, 0), new Vector3(0.8f, 0.12f, 1.02f), "Paper", new Vector3(0, 0, -6));
        for (int i = 0; i < 9; i++) // lines of writing
        {
            float z = -0.38f + i * 0.09f;
            k.Box(new Vector3(-0.42f, 0.205f, z), new Vector3(k.R(0.4f, 0.62f), 0.005f, 0.025f), "Ink", new Vector3(0, 0, 6));
            if (i % 3 != 2) k.Box(new Vector3(0.42f, 0.205f, z), new Vector3(k.R(0.35f, 0.62f), 0.005f, 0.025f), "Ink", new Vector3(0, 0, -6));
        }
        k.Sphere(new Vector3(0.42f, 0.22f, 0.25f), 0.12f, "SoulInk", 8, 5, new Vector3(1, 0.1f, 1)); // a glowing glyph
        k.Box(new Vector3(0.05f, 0.1f, 0.62f), new Vector3(0.08f, 0.02f, 0.5f), "BookPurple", new Vector3(30, 0, 0));
        k.Pop();
        // inkwell and quill on a side shelf
        k.Box(new Vector3(0.75f, 1.15f, 0.1f), new Vector3(0.4f, 0.06f, 0.4f), "WoodDark");
        k.Cyl(new Vector3(0.75f, 1.18f, 0.1f), 0.11f, 0.08f, 0.16f, "Obsidian", 8);
        k.Cyl(new Vector3(0.75f, 1.335f, 0.1f), 0.06f, 0.06f, 0.01f, "SoulInk", 8, default, true);
        k.Sphere(new Vector3(0.82f, 1.65f, 0.12f), 0.3f, "Quill", 6, 6, new Vector3(0.12f, 1f, 0.03f), new Vector3(0, 30, -18));
        return k;
    }

    private static MeshKit Candles()
    {
        var k = new MeshKit { Rng = new System.Random(5) };
        k.Cyl(Vector3.zero, 0.32f, 0.3f, 0.03f, "Wax", 10);
        Vector3[] spots = { new Vector3(0, 0, 0), new Vector3(0.17f, 0, 0.06f), new Vector3(-0.15f, 0, 0.1f), new Vector3(0.05f, 0, -0.17f), new Vector3(-0.1f, 0, -0.12f) };
        foreach (Vector3 s in spots)
        {
            float h = k.R(0.18f, 0.55f), r = k.R(0.045f, 0.075f);
            k.Cyl(s, r, r * 0.95f, h, "Wax", 7);
            k.Sphere(s + new Vector3(r * 0.9f, h * 0.75f, 0), r * 0.3f, "Wax", 5, 4, new Vector3(0.7f, 1.6f, 0.7f)); // a drip
            k.Box(s + Vector3.up * (h + 0.02f), new Vector3(0.01f, 0.04f, 0.01f), "Ink");
        }
        return k;
    }

    // The way down: two towers of giant books with obsidian cores, a lintel tome, a horned skull, steps of stone.
    private static MeshKit Hellgate()
    {
        var k = new MeshKit { Rng = new System.Random(13) };
        for (int s = 0; s < 3; s++) k.Cyl(new Vector3(0, s * 0.18f, 0), 4.6f - s * 0.45f, 4.6f - s * 0.45f, 0.18f, s == 2 ? "Obsidian" : "StoneDark", 16, default, true, 0.5f);
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * 3f, y = 0.54f;
            k.Box(new Vector3(x, 4.1f, 0), new Vector3(1.0f, 7.2f, 1.0f), "Obsidian");
            for (int i = 0; i < 9; i++)
            {
                Vector3 size = new Vector3(k.R(1.7f, 2.1f), k.R(0.55f, 0.85f), k.R(1.4f, 1.7f));
                Book(k, new Vector3(x + k.R(-0.12f, 0.12f), y + size.y / 2, 0), size, k.R(-12, 12) + (i % 2) * 90, BookMats[k.RI(0, BookMats.Length)]);
                y += size.y;
            }
            k.Box(new Vector3(x, y + 0.1f, 0), new Vector3(1.4f, 0.2f, 1.4f), "Gold");
            k.Horn(new Vector3(x + side * 0.4f, y + 0.2f, 0), new Vector3(0, 0, -side * 25), 1.6f, 0.22f, 70f, "Bone");
        }
        // lintel: one great closed tome
        Book(k, new Vector3(0, 7.95f, 0), new Vector3(7.8f, 0.9f, 1.9f), 0, "BookBlack");
        k.Box(new Vector3(0, 8.42f, -0.97f), new Vector3(7.4f, 0.12f, 0.06f), "Gold");
        // keystone skull with horns
        Skull(k, new Vector3(0, 8.3f, -0.6f), 0.75f);
        k.Horn(new Vector3(-0.55f, 9.3f, -0.6f), new Vector3(0, 0, 40), 1.8f, 0.2f, -80f, "Bone");
        k.Horn(new Vector3(0.55f, 9.3f, -0.6f), new Vector3(0, 0, -40), 1.8f, 0.2f, 80f, "Bone");
        // gold rim of the opening, and runes along it
        int n = 18;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.PI * i / n;
            Vector3 p = new Vector3(Mathf.Cos(a) * 2.35f, 0.54f + 2.3f + Mathf.Sin(a) * 4.4f * 0.98f, -0.55f);
            if (i % 2 == 0) k.Box(p, new Vector3(0.22f, 0.22f, 0.12f), "Rune", new Vector3(0, 0, a * Mathf.Rad2Deg));
        }
        return k;
    }

    // The Binder's stall: a counter with a velvet top and wares, shelves of oddities behind, a hanging book sign.
    private static MeshKit Bindery()
    {
        var k = new MeshKit { Rng = new System.Random(21) };
        k.Box(new Vector3(0, 0.55f, 0), new Vector3(4.2f, 1.1f, 1.1f), "Wood");
        k.Box(new Vector3(0, 1.13f, 0), new Vector3(4.4f, 0.07f, 1.25f), "Velvet");
        k.Box(new Vector3(0, 1.1f, -0.63f), new Vector3(4.4f, 0.06f, 0.04f), "Gold");
        for (int i = -1; i <= 1; i++) k.Box(new Vector3(i * 1.3f, 0.55f, -0.56f), new Vector3(0.9f, 0.7f, 0.04f), "WoodDark");
        // wares on the counter: little stands for the accessories (filled in the scene), a ledger, coins of ink
        Book(k, new Vector3(1.55f, 1.25f, 0.1f), new Vector3(0.6f, 0.12f, 0.45f), 20, "BookBrown");
        k.Cyl(new Vector3(-1.7f, 1.16f, 0.2f), 0.18f, 0.14f, 0.12f, "Obsidian", 8);
        for (int i = 0; i < 6; i++) k.Sphere(new Vector3(-1.7f + k.R(-0.08f, 0.08f), 1.3f + i * 0.02f, 0.2f + k.R(-0.08f, 0.08f)), 0.05f, "SoulInk", 6, 4);
        // the back shelves
        k.Box(new Vector3(0, 2.2f, 1.6f), new Vector3(4.6f, 4.4f, 0.12f), "WoodDark");
        for (int s = 0; s < 4; s++)
        {
            float y = 0.6f + s * 1.0f;
            k.Box(new Vector3(0, y, 1.35f), new Vector3(4.6f, 0.07f, 0.5f), "Wood");
            float x = -2.1f;
            while (x < 2.0f)
            {
                double r = k.Rng.NextDouble();
                if (r < 0.3) { float h = k.R(0.25f, 0.5f); k.Cyl(new Vector3(x + 0.12f, y + 0.035f, 1.3f), 0.12f, 0.1f, h, "Glass", 8); k.Cyl(new Vector3(x + 0.12f, y + 0.035f + h, 1.3f), 0.07f, 0.07f, 0.07f, "Wood", 6); x += 0.32f; }
                else if (r < 0.42) { Skull(k, new Vector3(x + 0.17f, y + 0.035f, 1.3f), 0.14f); x += 0.38f; }
                else if (r < 0.55) { k.Box(new Vector3(x + 0.2f, y + 0.17f, 1.3f), new Vector3(0.35f, 0.28f, 0.3f), "Leather", new Vector3(0, k.R(-20, 20), 0)); x += 0.45f; }
                else { float bh = k.R(0.4f, 0.75f), bw = k.R(0.08f, 0.15f); k.Box(new Vector3(x + bw / 2, y + 0.035f + bh / 2, 1.3f), new Vector3(bw, bh, 0.35f), BookMats[k.RI(0, BookMats.Length)]); x += bw + 0.01f; }
            }
        }
        k.Box(new Vector3(-2.3f, 2.2f, 1.35f), new Vector3(0.14f, 4.4f, 0.6f), "Wood");
        k.Box(new Vector3(2.3f, 2.2f, 1.35f), new Vector3(0.14f, 4.4f, 0.6f), "Wood");
        k.Horn(new Vector3(-2.3f, 4.4f, 1.35f), new Vector3(0, 0, 20), 0.8f, 0.13f, 60f, "Bone");
        k.Horn(new Vector3(2.3f, 4.4f, 1.35f), new Vector3(0, 0, -20), 0.8f, 0.13f, -60f, "Bone");
        // posts and a crossbeam carrying the sign
        k.Box(new Vector3(-2.15f, 2.4f, -0.4f), new Vector3(0.16f, 4.8f, 0.16f), "WoodDark");
        k.Box(new Vector3(2.15f, 2.4f, -0.4f), new Vector3(0.16f, 4.8f, 0.16f), "WoodDark");
        k.Box(new Vector3(0, 4.75f, -0.4f), new Vector3(4.6f, 0.18f, 0.18f), "WoodDark");
        Book(k, new Vector3(0, 4.05f, -0.45f), new Vector3(1.8f, 0.85f, 0.14f), 0, "BookRed");
        k.Box(new Vector3(0, 4.05f, -0.53f), new Vector3(1.2f, 0.35f, 0.02f), "Gold");
        k.Cyl(new Vector3(-0.6f, 4.45f, -0.45f), 0.015f, 0.015f, 0.32f, "Iron", 4);
        k.Cyl(new Vector3(0.6f, 4.45f, -0.45f), 0.015f, 0.015f, 0.32f, "Iron", 4);
        return k;
    }

    // The Scribe: a tall hooded keeper of the Codex, hovering, all robe and shadow, two embers for eyes, a quill
    // as long as an arm and a book under the other.
    private static MeshKit Scribe()
    {
        var k = new MeshKit { Rng = new System.Random(31) };
        k.Cyl(new Vector3(0, 0.35f, 0), 0.62f, 0.26f, 1.55f, "Robe", 10);
        for (int i = 0; i < 10; i++) // tattered hem
        {
            float a = i / 10f * Mathf.PI * 2f + 0.3f;
            k.Cyl(new Vector3(Mathf.Cos(a) * 0.55f, 0.38f, Mathf.Sin(a) * 0.55f), 0.13f, 0f, k.R(0.25f, 0.45f), "RobeDark", 4, new Vector3(180, 0, 0));
        }
        k.Sphere(new Vector3(0, 1.85f, 0), 0.36f, "Robe", 8, 6, new Vector3(1.25f, 0.6f, 0.9f));       // shoulders
        k.Box(new Vector3(0, 1.4f, -0.27f), new Vector3(0.12f, 0.9f, 0.03f), "Gold");                   // stole
        k.Sphere(new Vector3(0, 2.25f, 0.02f), 0.3f, "Robe", 8, 6, new Vector3(1f, 1.1f, 1.1f));         // hood
        k.Cyl(new Vector3(0, 2.4f, 0.12f), 0.18f, 0f, 0.45f, "Robe", 6, new Vector3(-55, 0, 0));          // hood point
        k.Sphere(new Vector3(0, 2.2f, -0.06f), 0.22f, "Void", 8, 6, new Vector3(1f, 1.1f, 0.55f));         // the dark
        k.Sphere(new Vector3(-0.08f, 2.24f, -0.29f), 0.035f, "Glow", 6, 4);
        k.Sphere(new Vector3(0.08f, 2.24f, -0.29f), 0.035f, "Glow", 6, 4);
        // sleeves and skeletal hands
        k.Cyl(new Vector3(0.38f, 1.85f, 0), 0.13f, 0.17f, 0.75f, "Robe", 7, new Vector3(-60, 0, 40));
        k.Cyl(new Vector3(-0.38f, 1.85f, 0), 0.13f, 0.17f, 0.7f, "Robe", 7, new Vector3(-75, 0, -30));
        k.Sphere(new Vector3(0.72f, 1.62f, -0.4f), 0.07f, "Bone", 6, 4);
        k.Sphere(new Vector3(-0.62f, 1.6f, -0.45f), 0.07f, "Bone", 6, 4);
        // the quill, raised; the book, held
        k.Sphere(new Vector3(0.8f, 2.15f, -0.45f), 0.55f, "Quill", 6, 6, new Vector3(0.14f, 1f, 0.03f), new Vector3(10, 20, -15));
        k.Cyl(new Vector3(0.72f, 1.62f, -0.42f), 0.012f, 0.004f, 0.3f, "Ink", 4, new Vector3(180, 0, 15));
        Book(k, new Vector3(-0.6f, 1.5f, -0.5f), new Vector3(0.5f, 0.12f, 0.38f), 0, "BookPurple");
        k.Box(new Vector3(-0.6f, 1.5f, -0.7f), new Vector3(0.05f, 0.06f, 0.06f), "Gold");
        return k;
    }

    // The Binder: a round little demon of a shopkeeper, horns, spectacles, an apron, and a bundle of books on his back.
    private static MeshKit Binder()
    {
        var k = new MeshKit { Rng = new System.Random(41) };
        k.Cyl(new Vector3(-0.2f, 0, 0), 0.12f, 0.14f, 0.45f, "DemonSkin", 6);                          // legs
        k.Cyl(new Vector3(0.2f, 0, 0), 0.12f, 0.14f, 0.45f, "DemonSkin", 6);
        k.Box(new Vector3(-0.2f, 0.05f, -0.06f), new Vector3(0.22f, 0.1f, 0.32f), "Obsidian");          // hooves
        k.Box(new Vector3(0.2f, 0.05f, -0.06f), new Vector3(0.22f, 0.1f, 0.32f), "Obsidian");
        k.Sphere(new Vector3(0, 0.85f, 0), 0.5f, "DemonSkin", 10, 7, new Vector3(1.05f, 0.95f, 0.9f));  // belly
        k.Box(new Vector3(0, 0.78f, -0.38f), new Vector3(0.7f, 0.7f, 0.12f), "Leather", new Vector3(8, 0, 0)); // apron
        k.Box(new Vector3(0, 0.72f, -0.45f), new Vector3(0.36f, 0.2f, 0.04f), "Gold");                   // apron pocket
        k.Sphere(new Vector3(0, 1.5f, -0.04f), 0.34f, "DemonSkin", 9, 7, new Vector3(1.05f, 0.95f, 1f)); // head
        k.Box(new Vector3(0, 1.36f, -0.3f), new Vector3(0.36f, 0.08f, 0.06f), "Bone");                   // grin
        k.Sphere(new Vector3(-0.12f, 1.55f, -0.3f), 0.075f, "Glow", 6, 4);
        k.Sphere(new Vector3(0.12f, 1.55f, -0.3f), 0.075f, "Glow", 6, 4);
        k.Cyl(new Vector3(-0.12f, 1.55f, -0.34f), 0.1f, 0.1f, 0.02f, "Glass", 10, new Vector3(-90, 0, 0)); // spectacles
        k.Cyl(new Vector3(0.12f, 1.55f, -0.34f), 0.1f, 0.1f, 0.02f, "Glass", 10, new Vector3(-90, 0, 0));
        k.Box(new Vector3(0, 1.56f, -0.36f), new Vector3(0.1f, 0.02f, 0.02f), "Gold");
        k.Cyl(new Vector3(-0.3f, 1.55f, 0), 0.09f, 0f, 0.3f, "DemonSkin", 5, new Vector3(0, 0, 70));     // ears
        k.Cyl(new Vector3(0.3f, 1.55f, 0), 0.09f, 0f, 0.3f, "DemonSkin", 5, new Vector3(0, 0, -70));
        k.Horn(new Vector3(-0.18f, 1.75f, 0), new Vector3(-10, 0, 30), 0.65f, 0.09f, -110f, "Bone");
        k.Horn(new Vector3(0.18f, 1.75f, 0), new Vector3(-10, 0, -30), 0.65f, 0.09f, -110f, "Bone");
        // arms resting on the belly, a ledger quill behind one ear
        k.Cyl(new Vector3(-0.45f, 1.05f, -0.05f), 0.09f, 0.08f, 0.5f, "DemonSkin", 6, new Vector3(-70, 0, -25));
        k.Cyl(new Vector3(0.45f, 1.05f, -0.05f), 0.09f, 0.08f, 0.5f, "DemonSkin", 6, new Vector3(-70, 0, 25));
        k.Sphere(new Vector3(-0.35f, 0.95f, -0.5f), 0.09f, "DemonSkin", 6, 4);
        k.Sphere(new Vector3(0.35f, 0.95f, -0.5f), 0.09f, "DemonSkin", 6, 4);
        k.Sphere(new Vector3(0.38f, 1.7f, 0.05f), 0.22f, "Quill", 5, 5, new Vector3(0.1f, 1f, 0.03f), new Vector3(0, 0, -40));
        // tail
        k.Horn(new Vector3(0, 0.55f, 0.4f), new Vector3(70, 0, 0), 0.9f, 0.06f, -90f, "DemonSkin", 6);
        // the pack of books: a frame, a tall bundle, straps
        k.Box(new Vector3(0, 1.05f, 0.55f), new Vector3(0.8f, 1.1f, 0.12f), "WoodDark");
        float y = 0.55f;
        for (int i = 0; i < 6; i++)
        {
            Vector3 size = new Vector3(k.R(0.6f, 0.85f), k.R(0.14f, 0.22f), k.R(0.4f, 0.5f));
            Book(k, new Vector3(k.R(-0.05f, 0.05f), y + size.y / 2, 0.85f), size, k.R(-15, 15), BookMats[k.RI(0, BookMats.Length)]);
            y += size.y;
        }
        k.Box(new Vector3(-0.25f, 1.2f, 0.15f), new Vector3(0.06f, 0.9f, 0.4f), "Leather", new Vector3(20, 0, 0));
        k.Box(new Vector3(0.25f, 1.2f, 0.15f), new Vector3(0.06f, 0.9f, 0.4f), "Leather", new Vector3(20, 0, 0));
        k.Cyl(new Vector3(0, y, 0.85f), 0.05f, 0.05f, 0.22f, "Wax", 6);
        k.Box(new Vector3(0, y + 0.24f, 0.85f), new Vector3(0.01f, 0.03f, 0.01f), "Ink");
        return k;
    }

    // The Peddler: Charon's tout, met in the levels. A hunched, hooded thing sat on a rug of wares, a lantern on a
    // crooked staff in one bony hand and an obol held out in the other, a pack of jars and pouches on his back. Faces -z.
    private static MeshKit Peddler()
    {
        var k = new MeshKit { Rng = new System.Random(61) };
        // the rug and its wares
        k.Box(new Vector3(0, 0.015f, -0.35f), new Vector3(2.6f, 0.03f, 1.7f), "Gold");
        k.Box(new Vector3(0, 0.025f, -0.35f), new Vector3(2.4f, 0.04f, 1.5f), "BookRed");
        for (int i = 0; i < 4; i++) // potions
        {
            Vector3 p = new Vector3(-0.85f + i * 0.2f, 0.05f, -0.85f + (i % 2) * 0.15f);
            float h = k.R(0.22f, 0.32f);
            k.Cyl(p, 0.08f, 0.08f, h, "Glass", 7);
            k.Sphere(p + Vector3.up * (h * 0.45f), 0.07f, "Lava", 6, 4);
            k.Cyl(p + Vector3.up * h, 0.03f, 0.03f, 0.06f, "Wax", 5);
        }
        k.Sphere(new Vector3(0.75f, 0.05f, -0.8f), 0.28f, "Gold", 8, 5, new Vector3(1f, 0.35f, 1f));      // a heap of obols
        k.Cyl(new Vector3(0.62f, 0.12f, -0.62f), 0.06f, 0.06f, 0.015f, "Gold", 8, new Vector3(70, 30, 0));
        Skull(k, new Vector3(0.35f, 0.05f, -1.0f), 0.1f);
        k.Box(new Vector3(-0.4f, 0.08f, -1.05f), new Vector3(0.45f, 0.07f, 0.12f), "Paper", new Vector3(0, 25, 0)); // a scroll
        // the body, squatting, hunched forward
        k.Cyl(new Vector3(0, 0.04f, 0.15f), 0.6f, 0.32f, 1.05f, "Robe", 9);
        for (int i = 0; i < 9; i++) // ragged hem
        {
            float a = i / 9f * Mathf.PI * 2f + 0.2f;
            k.Cyl(new Vector3(Mathf.Cos(a) * 0.55f, 0.06f, 0.15f + Mathf.Sin(a) * 0.55f), 0.12f, 0f, k.R(0.2f, 0.35f), "RobeDark", 4, new Vector3(180, 0, 0));
        }
        k.Sphere(new Vector3(0, 1.1f, 0.05f), 0.36f, "Robe", 8, 6, new Vector3(1.25f, 0.7f, 1.05f));     // shoulders
        k.Sphere(new Vector3(0, 1.32f, -0.18f), 0.28f, "Robe", 8, 6, new Vector3(1f, 1.05f, 1.15f));    // hood, pushed forward
        k.Cyl(new Vector3(0, 1.48f, -0.02f), 0.14f, 0f, 0.4f, "Robe", 6, new Vector3(-65, 0, 0));        // hood point, drooping back
        k.Sphere(new Vector3(0, 1.28f, -0.36f), 0.19f, "Void", 8, 6, new Vector3(1f, 1.1f, 0.5f));      // the dark under it
        k.Cyl(new Vector3(-0.07f, 1.31f, -0.45f), 0.045f, 0.045f, 0.012f, "Gold", 8, new Vector3(-90, 0, 0)); // coins for eyes
        k.Cyl(new Vector3(0.07f, 1.31f, -0.45f), 0.045f, 0.045f, 0.012f, "Gold", 8, new Vector3(-90, 0, 0));
        // right arm out, an obol between two bony fingers
        k.Cyl(new Vector3(0.32f, 1.05f, -0.1f), 0.1f, 0.08f, 0.6f, "Robe", 6, new Vector3(-75, 0, 25));
        k.Sphere(new Vector3(0.48f, 0.95f, -0.62f), 0.07f, "Bone", 6, 4);
        k.Cyl(new Vector3(0.48f, 1.04f, -0.68f), 0.07f, 0.07f, 0.015f, "Gold", 10, new Vector3(-80, 0, 0));
        // left hand on the staff; the lantern on its crook
        k.Cyl(new Vector3(-0.34f, 1.0f, -0.05f), 0.1f, 0.08f, 0.5f, "Robe", 6, new Vector3(-40, 0, -30));
        k.Sphere(new Vector3(-0.6f, 0.9f, -0.25f), 0.07f, "Bone", 6, 4);
        k.Cyl(new Vector3(-0.62f, 0.03f, -0.25f), 0.035f, 0.03f, 2.55f, "WoodDark", 6);
        k.Box(new Vector3(-0.78f, 2.55f, -0.25f), new Vector3(0.38f, 0.05f, 0.05f), "WoodDark", new Vector3(0, 0, -12));
        k.Cyl(new Vector3(-0.94f, 2.22f, -0.25f), 0.012f, 0.012f, 0.32f, "Iron", 4);
        k.Box(new Vector3(-0.94f, 2.19f, -0.25f), new Vector3(0.24f, 0.04f, 0.24f), "Iron");
        k.Box(new Vector3(-0.94f, 2.02f, -0.25f), new Vector3(0.15f, 0.26f, 0.15f), "Glow");
        k.Box(new Vector3(-0.94f, 1.87f, -0.25f), new Vector3(0.22f, 0.04f, 0.22f), "Iron");
        // the pack: a frame of jars, pouches and a rolled blanket
        k.Box(new Vector3(0, 1.0f, 0.55f), new Vector3(0.95f, 1.15f, 0.45f), "Leather", new Vector3(-8, 0, 0));
        k.Cyl(new Vector3(0, 1.62f, 0.62f), 0.2f, 0.2f, 0.95f, "BookBrown", 8, new Vector3(0, 0, 90));
        k.Cyl(new Vector3(-0.3f, 1.72f, 0.48f), 0.1f, 0.09f, 0.3f, "Glass", 7);
        k.Cyl(new Vector3(0.05f, 1.72f, 0.5f), 0.09f, 0.08f, 0.24f, "Glass", 7);
        k.Sphere(new Vector3(0.05f, 1.8f, 0.5f), 0.06f, "Rune", 6, 4);
        k.Sphere(new Vector3(0.38f, 0.75f, 0.72f), 0.17f, "Leather", 7, 5, new Vector3(1f, 1.2f, 0.9f)); // pouches
        k.Sphere(new Vector3(-0.38f, 0.7f, 0.72f), 0.15f, "Leather", 7, 5, new Vector3(1f, 1.2f, 0.9f));
        k.Cyl(new Vector3(0.38f, 0.92f, 0.72f), 0.05f, 0.03f, 0.06f, "Gold", 6);
        return k;
    }

    private static MeshKit FloatingBook()
    {
        var k = new MeshKit { Rng = new System.Random(51) };
        k.Box(new Vector3(-0.17f, 0.03f, 0), new Vector3(0.34f, 0.02f, 0.46f), "BookRed", new Vector3(0, 0, 14));
        k.Box(new Vector3(0.17f, 0.03f, 0), new Vector3(0.34f, 0.02f, 0.46f), "BookRed", new Vector3(0, 0, -14));
        k.Box(new Vector3(-0.16f, 0.06f, 0), new Vector3(0.31f, 0.04f, 0.42f), "Paper", new Vector3(0, 0, 14));
        k.Box(new Vector3(0.16f, 0.06f, 0), new Vector3(0.31f, 0.04f, 0.42f), "Paper", new Vector3(0, 0, -14));
        for (int i = 0; i < 4; i++) k.Box(new Vector3(-0.16f, 0.085f, -0.13f + i * 0.08f), new Vector3(0.2f, 0.004f, 0.02f), "Ink", new Vector3(0, 0, 14));
        k.Sphere(new Vector3(0.16f, 0.09f, 0), 0.07f, "SoulInk", 6, 4, new Vector3(1, 0.1f, 1));
        return k;
    }

    // The Library's floor: a disc of stone slabs with lava glowing through the joints, a ring of runes, and a rim.
    private static MeshKit Floor()
    {
        var k = new MeshKit { Rng = new System.Random(61) };
        k.Cyl(new Vector3(0, -0.4f, 0), 14.6f, 14.6f, 0.3f, "Lava", 48);   // the glow under the joints
        float[] rings = { 0f, 2.4f, 5f, 7.8f, 10.6f, 13.4f };
        for (int r = 0; r < rings.Length - 1; r++)
        {
            int sectors = r == 0 ? 1 : 8 + r * 6;
            float r0 = rings[r] + 0.06f, r1 = rings[r + 1] - 0.06f;
            for (int s = 0; s < sectors; s++)
            {
                float a0 = (s + 0.02f) / sectors * Mathf.PI * 2f, a1 = (s + 0.98f) / sectors * Mathf.PI * 2f;
                float top = k.R(-0.03f, 0.03f);
                string m = (r + s) % 3 == 0 ? "StoneDark" : "Stone";
                if (r == 0) { k.Cyl(new Vector3(0, -0.35f, 0), r1, r1, 0.35f + top, "StoneDark", 16); continue; }
                Slab(k, r0, r1, a0, a1, -0.35f, top, m);
            }
        }
        // the rune ring and the inner sigil
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * Mathf.PI * 2f;
            k.Box(new Vector3(Mathf.Cos(a) * 3.7f, 0.01f, Mathf.Sin(a) * 3.7f), new Vector3(0.35f, 0.02f, 0.12f), "Rune", new Vector3(0, -a * Mathf.Rad2Deg + (i % 2) * 45, 0));
        }
        for (int i = 0; i < 5; i++) // a five-pointed star of gold inlay in the centre
        {
            float a0 = i / 5f * Mathf.PI * 2f, a1 = (i + 2) / 5f * Mathf.PI * 2f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * 2.1f, p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * 2.1f;
            Vector3 mid = (p0 + p1) / 2;
            k.Box(mid + Vector3.up * 0.01f, new Vector3((p1 - p0).magnitude, 0.02f, 0.08f), "Gold", new Vector3(0, -Mathf.Atan2(p1.z - p0.z, p1.x - p0.x) * Mathf.Rad2Deg, 0));
        }
        // the rim: a low wall of broken stones
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f;
            float h = k.R(0.3f, 1.1f);
            k.Box(new Vector3(Mathf.Cos(a) * 13.9f, h / 2 - 0.1f, Mathf.Sin(a) * 13.9f), new Vector3(1.0f, h, k.R(0.6f, 1f)), "StoneDark", new Vector3(k.R(-8, 8), -a * Mathf.Rad2Deg + 90, k.R(-8, 8)));
        }
        return k;
    }

    // One annular slab, flat-topped, with sides.
    private static void Slab(MeshKit k, float r0, float r1, float a0, float a1, float bottom, float top, string m)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) * r1 / 1.2f));
        for (int i = 0; i < steps; i++)
        {
            float b0 = Mathf.Lerp(a0, a1, (float)i / steps), b1 = Mathf.Lerp(a0, a1, (float)(i + 1) / steps);
            Vector3 D(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 i0 = D(b0) * r0, i1 = D(b1) * r0, o0 = D(b0) * r1, o1 = D(b1) * r1;
            Vector3 up = Vector3.up * top, dn = Vector3.up * bottom;
            k.Quad(i0 + up, i1 + up, o1 + up, o0 + up, m);           // top
            k.Quad(o0 + up, o1 + up, o1 + dn, o0 + dn, m);           // outer side
            k.Quad(i1 + up, i0 + up, i0 + dn, i1 + dn, m);           // inner side
            if (i == 0) k.Quad(i0 + up, o0 + up, o0 + dn, i0 + dn, m);
            if (i == steps - 1) k.Quad(o1 + up, i1 + up, i1 + dn, o1 + dn, m);
        }
    }

    // The rock the Library sits on, hanging over the abyss: a jagged inverted cone.
    private static MeshKit Island()
    {
        var k = new MeshKit { Rng = new System.Random(71) };
        k.Cyl(new Vector3(0, -0.4f, 0), 14.8f, 3f, 16f, "StoneDark", 14, new Vector3(180, 0, 0));
        for (int i = 0; i < 22; i++)
        {
            float a = k.R(0, Mathf.PI * 2f), r = k.R(6f, 13f), y = -k.R(2f, 9f);
            k.Cyl(new Vector3(Mathf.Cos(a) * r * (1 + y / 20f), y, Mathf.Sin(a) * r * (1 + y / 20f)), k.R(1f, 2.2f), 0f, k.R(2f, 5f), i % 4 == 0 ? "Obsidian" : "Stone", 5, new Vector3(180, 0, 0));
        }
        for (int i = 0; i < 6; i++) // lava seeping from the rock
        {
            float a = i / 6f * Mathf.PI * 2f + 0.4f;
            k.Box(new Vector3(Mathf.Cos(a) * 12.6f, -4f, Mathf.Sin(a) * 12.6f), new Vector3(0.5f, 7f, 0.3f), "Lava", new Vector3(0, -a * Mathf.Rad2Deg, 18));
        }
        return k;
    }

    private static MeshKit BrokenPillar()
    {
        var k = new MeshKit { Rng = new System.Random(81) };
        k.Box(new Vector3(0, 0.25f, 0), new Vector3(1.6f, 0.5f, 1.6f), "StoneDark");
        k.Cyl(new Vector3(0, 0.5f, 0), 0.6f, 0.55f, 3.2f, "Stone", 8);
        k.Cyl(new Vector3(0, 3.7f, 0), 0.55f, 0.35f, 0.4f, "Stone", 8, new Vector3(0, 0, 12));
        k.Box(new Vector3(1.0f, 0.18f, 0.6f), new Vector3(0.8f, 0.36f, 0.6f), "Stone", new Vector3(0, 30, 10));
        for (int i = 0; i < 3; i++) Book(k, new Vector3(-0.9f, 0.1f + i * 0.17f, -0.5f), new Vector3(0.7f, 0.16f, 0.5f), k.R(-40, 40), BookMats[k.RI(0, BookMats.Length)]);
        k.Box(new Vector3(0, 1.8f, 0), new Vector3(1.26f, 0.12f, 1.26f), "Gold", new Vector3(0, 22, 0));
        return k;
    }

    private static MeshKit BonePile()
    {
        var k = new MeshKit { Rng = new System.Random(91) };
        for (int i = 0; i < 9; i++)
            k.Cyl(new Vector3(k.R(-0.5f, 0.5f), 0.05f, k.R(-0.5f, 0.5f)), 0.05f, 0.04f, k.R(0.5f, 0.9f), "Bone", 5, new Vector3(90, k.R(0, 360), 0));
        Skull(k, new Vector3(0.1f, 0.05f, 0), 0.22f);
        Skull(k, new Vector3(-0.4f, 0f, 0.3f), 0.17f);
        return k;
    }

    private static MeshKit Lantern()
    {
        var k = new MeshKit { Rng = new System.Random(95) };
        k.Cyl(new Vector3(0, 0, 0), 0.22f, 0.22f, 0.05f, "Iron", 6);
        k.Cyl(new Vector3(0, 0.05f, 0), 0.16f, 0.16f, 0.4f, "LampGlass", 6);
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f;
            k.Box(new Vector3(Mathf.Cos(a) * 0.19f, 0.25f, Mathf.Sin(a) * 0.19f), new Vector3(0.03f, 0.45f, 0.03f), "Iron");
        }
        k.Cyl(new Vector3(0, 0.45f, 0), 0.24f, 0.05f, 0.18f, "Iron", 6);
        k.Cyl(new Vector3(0, 0.62f, 0), 0.05f, 0.05f, 0.08f, "Iron", 6, new Vector3(90, 0, 0));
        return k;
    }

    // A hanging chain, 6 m, its top at y = 0.
    private static MeshKit Chain()
    {
        var k = new MeshKit();
        for (int i = 0; i < 30; i++)
            k.Box(new Vector3(0, -0.1f - i * 0.2f, 0), new Vector3(0.08f, 0.24f, 0.03f), "Iron", new Vector3(0, i % 2 * 90, 0));
        return k;
    }

    // A cauldron of soul ink bubbling by the Scribe's desk.
    private static MeshKit Cauldron()
    {
        var k = new MeshKit { Rng = new System.Random(99) };
        for (int i = 0; i < 3; i++)
        {
            float a = i / 3f * Mathf.PI * 2f;
            k.Cyl(new Vector3(Mathf.Cos(a) * 0.45f, 0, Mathf.Sin(a) * 0.45f), 0.07f, 0.05f, 0.4f, "Iron", 5);
        }
        k.Sphere(new Vector3(0, 0.75f, 0), 0.62f, "Iron", 10, 7, new Vector3(1, 0.8f, 1));
        k.Cyl(new Vector3(0, 1.1f, 0), 0.5f, 0.56f, 0.12f, "Iron", 10);
        k.Cyl(new Vector3(0, 1.17f, 0), 0.5f, 0.5f, 0.02f, "SoulInk", 10);
        return k;
    }
}
