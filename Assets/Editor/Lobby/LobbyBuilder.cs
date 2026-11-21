using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the Library (Assets/Scenes/Lobby.unity), the hub between runs: a round floor of stone over lava on a rock
/// hanging in an abyss, walled by bookshelves with giant ones looming beyond; the hellgate to the north, the Scribe's
/// corner to the west and the Binder's stall to the east; floating books, candles, chains, embers. Plus the game's
/// usual player/camera/HUD prefabs. Tools > Lobby > Build Lobby Scene (re-run after changing the props).
/// </summary>
public static class LobbyBuilder
{
    public const string ScenePath = "Assets/Scenes/Lobby.unity";

    [MenuItem("Tools/Lobby/Build Lobby Scene")]
    public static void Build()
    {
        LobbyProps.BuildAll();
        MetaArtImport.Run();
        MetaLocalization.Write();
        InkCounterPrefab.Build();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rng = new System.Random(2024);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        Transform world = new GameObject("Library").transform;

        // ---------------- the place
        Place("Floor", world, Vector3.zero, 0);
        Place("Island", world, Vector3.zero, 0);
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Lava Sea";
        sea.transform.SetParent(world);
        sea.transform.position = new Vector3(0, -34f, 0);
        sea.transform.localScale = Vector3.one * 30f;
        Object.DestroyImmediate(sea.GetComponent<Collider>());
        sea.GetComponent<MeshRenderer>().sharedMaterial = LobbyProps.Mat("Lava");

        // A ring of shelves round the rim (a gap behind the gate), giants beyond in the dark.
        Transform shelves = new GameObject("Shelves").transform;
        shelves.SetParent(world);
        for (int i = 0; i < 20; i++)
        {
            float a = i / 20f * 360f;
            if (Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 14f) continue; // the gate's place (north, +z)
            Vector3 dir = Quaternion.Euler(0, -a, 0) * Vector3.right;
            Place("Bookshelf", shelves, dir * 14.6f + Vector3.down * 0.1f, Quaternion.LookRotation(-dir).eulerAngles.y + 180f);
        }
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * 360f + 11f;
            Vector3 dir = Quaternion.Euler(0, -a, 0) * Vector3.right;
            Transform giant = Place("Bookshelf", shelves, dir * R(28f, 34f) + Vector3.down * R(8f, 22f), Quaternion.LookRotation(-dir).eulerAngles.y + 180f + R(-8, 8));
            giant.localScale = Vector3.one * R(2.6f, 3.6f);
            giant.name = "Giant Shelf";
            Object.DestroyImmediate(giant.GetComponent<MeshCollider>());
        }

        // Chains hanging out of the dark.
        for (int i = 0; i < 14; i++)
        {
            float a = R(0, 360), r = R(9f, 22f);
            Vector3 at = Quaternion.Euler(0, a, 0) * Vector3.forward * r;
            Transform chain = Place("Chain", world, at + Vector3.up * R(14f, 22f), R(0, 90));
            chain.localScale = new Vector3(1.6f, R(2f, 3.5f), 1.6f);
        }

        // Pillars on the diagonals with books and candles; bones near the gate.
        foreach (float a in new[] { 45f, 135f, 225f, 315f })
        {
            Vector3 at = Quaternion.Euler(0, a, 0) * Vector3.forward * 10.2f;
            Place("BrokenPillar", world, at, a + 20f);
            Transform c = Place("Candles", world, at + new Vector3(0.9f, 0f, -0.8f), R(0, 360));
            Flames(c);
        }
        Place("BonePile", world, new Vector3(-3.6f, 0, 8.6f), 30);
        Place("BonePile", world, new Vector3(4.2f, 0, 8.2f), -60);

        // ---------------- the hellgate (north)
        Transform gate = Place("Hellgate", world, new Vector3(0, 0, 11.2f), 0);
        gate.name = "Hellgate";
        gate.gameObject.AddComponent<GatePortal>();
        Interact(gate, LobbyInteractable.Kind.Gate, null, 4.6f, 3.4f);
        Transform gc1 = Place("Candles", world, new Vector3(-4.6f, 0.55f, 9.4f), 0); Flames(gc1);
        Transform gc2 = Place("Candles", world, new Vector3(4.6f, 0.55f, 9.4f), 70); Flames(gc2);

        // ---------------- the Scribe's corner (west)
        Transform scribeCorner = new GameObject("Scribe Corner").transform;
        scribeCorner.SetParent(world);
        scribeCorner.position = new Vector3(-8.6f, 0, 1.2f);
        scribeCorner.rotation = Quaternion.Euler(0, -90, 0); // props face -z; this turns -z to +x, the middle
        Transform lectern = Place("Lectern", scribeCorner, new Vector3(-1.6f, 0, 0.9f), -20, local: true);
        PointLight(lectern, new Vector3(0, 2.2f, 0), new Color(0.75f, 0.3f, 1f), 5f, 3.5f);
        Transform cauldron = Place("Cauldron", scribeCorner, new Vector3(1.8f, 0, 1.6f), 0, local: true);
        PointLight(cauldron, new Vector3(0, 1.6f, 0), new Color(0.65f, 0.25f, 1f), 4f, 4f);
        Bubbles(cauldron);
        Transform pile1 = Place("BookPile", scribeCorner, new Vector3(-2.2f, 0, -1.4f), 30, local: true); Flames(pile1, true);
        Transform pile2 = Place("BookPile", scribeCorner, new Vector3(2.6f, 0, -0.6f), -50, local: true); Flames(pile2, true);
        Transform scribe = NPC("Scribe", scribeCorner, new Vector3(0, 0.25f, 0.2f), 0.14f, 0.9f);
        Interact(scribe, LobbyInteractable.Kind.Scribe, scribe.GetChild(0), 3.6f, 3.9f);

        // ---------------- the Compendium (south-west, by the spawn): a tome floating over a pedestal
        Transform comp = new GameObject("Compendium").transform;
        comp.SetParent(world);
        comp.position = new Vector3(-4.6f, 0, -5.4f);
        comp.rotation = Quaternion.LookRotation(-new Vector3(4.6f, 0, 5.4f)); // its front (-z) to the middle
        Place("Pedestal", comp, Vector3.zero, 0, local: true);
        Transform tome = Place("BigTome", comp, new Vector3(0, 2.05f, 0), 0, local: true);
        tome.localRotation = Quaternion.Euler(-28f, 0f, 0f);
        var tomeBob = tome.gameObject.AddComponent<FloatBob>();
        tomeBob.height = 0.1f;
        tomeBob.speed = 0.8f;
        PointLight(comp, new Vector3(0, 2.6f, -0.4f), new Color(0.7f, 0.35f, 1f), 3f, 4f);
        Interact(comp, LobbyInteractable.Kind.Compendium, null, 3f, 3.4f);

        // ---------------- the Bindery (east)
        Transform stall = Place("Bindery", world, new Vector3(9.4f, 0, 1.0f), 90); // its counter (-z) to the middle
        stall.name = "Bindery";
        var shelf = new GameObject("Wares").AddComponent<LobbyShelf>();
        shelf.transform.SetParent(stall, false);
        shelf.transform.localPosition = new Vector3(0, 1.2f, -0.15f);
        foreach (float x in new[] { -1.6f, 1.6f })
        {
            Transform lamp = Place("Lantern", stall, new Vector3(x, 3.6f, -0.45f), 0, local: true);
            PointLight(lamp, new Vector3(0, 0.25f, 0), new Color(1f, 0.6f, 0.25f), 3f, 5f);
            lamp.gameObject.AddComponent<FloatBob>().height = 0.03f;
        }
        Transform binder = NPC("Binder", stall, new Vector3(-3.1f, 0, -0.6f), 0f, 0f); // beside his counter, facing out
        Interact(binder, LobbyInteractable.Kind.Binder, binder.GetChild(0), 3.4f, 3.0f);
        Transform bp = Place("BookPile", world, new Vector3(11.6f, 0, -2.4f), 10); Flames(bp, true);

        // ---------------- books in the air
        for (int i = 0; i < 16; i++)
        {
            float a = R(0, 360), r = R(5f, 12.5f);
            Vector3 at = Quaternion.Euler(0, a, 0) * Vector3.forward * r + Vector3.up * R(3.2f, 8f);
            Transform book = Place("FloatingBook", world, at, R(0, 360));
            book.localScale = Vector3.one * R(1f, 1.8f);
            var bob = book.gameObject.AddComponent<FloatBob>();
            bob.height = R(0.2f, 0.5f);
            bob.speed = R(0.5f, 1.1f);
            bob.spin = R(-12f, 12f);
            bob.flap = R(8f, 18f);
        }

        // ---------------- light and air
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.12f, 0.05f, 0.14f);
        RenderSettings.ambientEquatorColor = new Color(0.2f, 0.06f, 0.06f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.12f, 0.04f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.09f, 0.02f, 0.03f);
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.skybox = Sky();

        var sun = new GameObject("Hell Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.55f, 0.45f);
        sun.intensity = 0.55f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(55, -35, 0);
        foreach (float a in new[] { 0f, 72f, 144f, 216f, 288f }) // lava glow from under the rim
            PointLight(world, Quaternion.Euler(0, a, 0) * Vector3.forward * 12f + Vector3.down * 1.2f, new Color(1f, 0.35f, 0.08f), 6f, 12f);
        PointLight(world, new Vector3(0, 0.6f, 0), new Color(0.7f, 0.25f, 1f), 3f, 7f); // the rune ring

        new GameObject("Ambience").AddComponent<LobbyAmbience>();
        new GameObject("Lobby Director").AddComponent<LobbyDirector>();

        // Invisible walls just inside the rim, and a net under the floor.
        Transform walls = new GameObject("Walls").transform;
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            var w = new GameObject("Wall").AddComponent<BoxCollider>();
            w.transform.SetParent(walls);
            w.transform.position = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 13.3f + Vector3.up * 3f;
            w.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            w.size = new Vector3(0.4f, 6f, 2f);
        }
        var net = new GameObject("Fall Net").AddComponent<BoxCollider>();
        net.isTrigger = true;
        net.transform.position = new Vector3(0, -20f, 0);
        net.size = new Vector3(200f, 2f, 200f);
        net.gameObject.AddComponent<DeathZone>(); // quietly reloads the Library

        // ---------------- the game's own pieces
        var spawn = new GameObject("PlayerSpawn").transform;
        spawn.position = new Vector3(0, 1.1f, -6.5f);
        GameObject player = Prefab("Assets/Prefabs/Player.prefab");
        player.transform.SetPositionAndRotation(spawn.position, Quaternion.identity);
        Prefab("Assets/Prefabs/PlayerCamera.prefab");
        Prefab("Assets/UI/Canvas.prefab");
        Prefab("Assets/Prefabs/EventSystem.prefab");
        Prefab("Assets/UI/Post Processing.prefab");
        Prefab("Assets/Prefabs/Backpack.prefab");

        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuild();
        Debug.Log("[LobbyBuilder] built " + ScenePath);
    }

    // ------------------------------------------------------------------ helpers

    private static Transform Place(string prefab, Transform parent, Vector3 pos, float yaw, bool local = false)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{LobbyProps.PrefabDir}/{prefab}.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
        go.transform.SetParent(parent, false);
        if (local) { go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(0, yaw, 0); }
        else go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        return go.transform;
    }

    private static GameObject Prefab(string path)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (p == null) { Debug.LogWarning("[LobbyBuilder] missing " + path); return null; }
        return (GameObject)PrefabUtility.InstantiatePrefab(p);
    }

    // An NPC: a root (it holds the interaction) with the model under it, hovering if asked.
    private static Transform NPC(string prefab, Transform parent, Vector3 pos, float hover, float hoverSpeed)
    {
        var root = new GameObject(prefab).transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        Transform model = Place(prefab, root, Vector3.zero, 0, local: true);
        model.name = prefab + " Model";
        if (hover > 0f)
        {
            var bob = model.gameObject.AddComponent<FloatBob>();
            bob.height = hover;
            bob.speed = hoverSpeed;
        }
        return root;
    }

    private static void Interact(Transform at, LobbyInteractable.Kind kind, Transform face, float radius, float promptHeight)
    {
        var li = at.gameObject.AddComponent<LobbyInteractable>();
        var so = new SerializedObject(li);
        so.FindProperty("kind").enumValueIndex = (int)kind;
        so.FindProperty("promptPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/InteractionPrompt.prefab");
        so.FindProperty("radius").floatValue = radius;
        so.FindProperty("promptHeight").floatValue = promptHeight;
        so.FindProperty("faceTowards").objectReferenceValue = face;
        so.FindProperty("bubbleHeight").floatValue = kind == LobbyInteractable.Kind.Scribe ? 3.0f : 2.25f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Flames on a candle cluster's wicks (found as its tallest points) or on a book pile's single candle.
    private static void Flames(Transform candles, bool single = false)
    {
        Mesh m = candles.GetComponent<MeshFilter>().sharedMesh;
        var tops = new List<Vector3>();
        if (single)
        {
            Vector3 best = Vector3.zero;
            foreach (Vector3 v in m.vertices) if (v.y > best.y) best = v;
            tops.Add(best);
        }
        else
        {
            // each candle's wick: the highest vertex in each little cluster
            foreach (Vector3 v in m.vertices)
            {
                if (v.y < 0.15f) continue;
                bool merged = false;
                for (int i = 0; i < tops.Count; i++)
                {
                    if (new Vector2(v.x - tops[i].x, v.z - tops[i].z).magnitude < 0.09f)
                    {
                        if (v.y > tops[i].y) tops[i] = v;
                        merged = true;
                        break;
                    }
                }
                if (!merged) tops.Add(v);
            }
        }
        for (int i = 0; i < tops.Count; i++)
        {
            var f = new GameObject("Flame").AddComponent<CandleFlame>();
            f.transform.SetParent(candles, false);
            f.transform.localPosition = tops[i] + Vector3.up * 0.04f;
            f.lightRange = 3.5f;
            f.lightIntensity = i == 0 ? 1.8f : 0f; // one light per cluster is plenty
        }
    }

    private static Light PointLight(Transform parent, Vector3 local, Color c, float intensity, float range)
    {
        var l = new GameObject("Light").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = local;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    // Soul ink bubbling in the cauldron.
    private static void Bubbles(Transform cauldron)
    {
        var go = new GameObject("Bubbles");
        go.transform.SetParent(cauldron, false);
        go.transform.localPosition = new Vector3(0, 1.2f, 0);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.22f, 1f), new Color(1f, 0.45f, 0.85f));
        var em = ps.emission;
        em.rateOverTime = 10f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;
        shape.rotation = new Vector3(-90, 0, 0);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/ChargePulse/ChargePulse_Glow.mat");
    }

    // A starless red-black sky: the camera carries over from the levels, so the Library needs its own.
    private static Material Sky()
    {
        string path = LobbyProps.MatDir + "/L_Sky.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_SunDisk", 0f);
        m.SetFloat("_AtmosphereThickness", 0.35f);
        m.SetColor("_SkyTint", new Color(0.45f, 0.08f, 0.06f));
        m.SetColor("_GroundColor", new Color(0.25f, 0.05f, 0.02f));
        m.SetFloat("_Exposure", 0.35f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void AddToBuild()
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (list.Exists(s => s.path == ScenePath)) return;
        int menu = list.FindIndex(s => s.path.EndsWith("MainMenu.unity"));
        list.Insert(menu + 1, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
