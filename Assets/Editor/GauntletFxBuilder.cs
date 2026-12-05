using System.IO;
using UnityEditor;
using UnityEngine;
using Module = UnityEngine.ParticleSystem;

/// <summary>
/// Draws the gauntlet styles' own particle textures and builds their effect prefabs (Tools > Gauntlet FX). The prefabs
/// are the content: run it again only to change them all at once.
/// </summary>
public static class GauntletFxBuilder
{
    private const string Root = "Assets/Prefabs/Skills/Gauntlets";

    private static readonly Color Fire = new Color(1f, 0.45f, 0.12f), FireHot = new Color(1f, 0.85f, 0.35f);
    private static readonly Color Ice = new Color(0.45f, 0.8f, 1f), IcePale = new Color(0.88f, 0.97f, 1f);
    private static readonly Color Bolt = new Color(1f, 0.92f, 0.3f), BoltPale = new Color(1f, 1f, 0.85f);
    private static readonly Color Wind = new Color(0.6f, 1f, 0.85f), WindPale = new Color(0.92f, 1f, 0.97f);
    private static readonly Color Earth = new Color(0.75f, 0.55f, 0.3f), EarthDark = new Color(0.42f, 0.3f, 0.18f);

    // ------------------------------------------------------------------ textures
    private delegate float Shape(float x, float y); // -1..1 each way; returns alpha 0..1

    /// <summary>White, with the shape as its alpha; or <paramref name="solid"/>, opaque where the shape is, shaded by it.</summary>
    private static void Tex(string name, int w, int h, Shape shape, int steps = 4, bool solid = false)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(shape((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f));
                a = Mathf.Round(a * steps) / steps; // stepped, to sit with the pixel art
                tex.SetPixel(x, y, solid ? new Color(a, a, a, a > 0f ? 1f : 0f) : new Color(1f, 1f, 1f, a));
            }
        string path = $"{Root}/Tex/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.filterMode = FilterMode.Point;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    private static float Hash(int i) => Mathf.Abs(Mathf.Sin(i * 12.9898f) * 43758.5453f) % 1f;

    private static void Textures()
    {
        Directory.CreateDirectory(Root + "/Tex");
        Tex("gx_glow", 32, 32, (x, y) => 1f - Mathf.Sqrt(x * x + y * y));
        Tex("gx_ring", 64, 64, (x, y) => 1f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.86f) / 0.1f, 2);
        Tex("gx_shard", 16, 48, (x, y) =>
        {
            float t = (y + 1f) * 0.5f;                                  // 0 at the base, 1 at the tip
            float half = t < 0.25f ? 0.55f + t * 1.4f : 0.9f * (1f - (t - 0.25f) / 0.75f);
            if (Mathf.Abs(x) > half) return 0f;
            if (Mathf.Abs(x) > half - 0.2f) return 0.35f;               // its edge
            return x < -0.1f ? 1f : 0.65f;                              // a lit face and a shaded one
        }, 20, true);
        Tex("gx_bolt", 16, 64, (x, y) =>
        {
            int seg = Mathf.FloorToInt((y + 1f) * 4f);                  // 8 segments, each leaning the other way
            float f = (y + 1f) * 4f - seg;
            float centre = Mathf.Lerp((Hash(seg) - 0.5f) * 1.2f, (Hash(seg + 1) - 0.5f) * 1.2f, f);
            return 1.3f - Mathf.Abs(x - centre) / 0.16f;
        }, 2);
        Tex("gx_puff", 32, 32, (x, y) =>
        {
            float a = 0f;
            for (int i = 0; i < 5; i++)
            {
                float cx = (Hash(i * 3 + 1) - 0.5f) * 0.9f, cy = (Hash(i * 3 + 2) - 0.5f) * 0.9f, r = 0.35f + Hash(i * 3 + 3) * 0.2f;
                a = Mathf.Max(a, 1f - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r);
            }
            return a * 1.6f;
        }, 3);
        Tex("gx_flame", 16, 32, (x, y) =>
        {
            float t = (y + 1f) * 0.5f;
            float half = t < 0.3f ? Mathf.Sqrt(t / 0.3f) * 0.8f : 0.8f * (1f - (t - 0.3f) / 0.7f);
            return (1f - Mathf.Abs(x) / Mathf.Max(0.01f, half)) * 2f;
        }, 3);
        Tex("gx_rock", 16, 16, (x, y) =>
        {
            // A lopsided chunk: how far inside its five edges
            float inside = Mathf.Min(Mathf.Min(0.8f - x, 0.9f + x), Mathf.Min(0.75f - y, 0.85f + y));
            inside = Mathf.Min(inside, Mathf.Min(1.1f - x - y, 1.2f + x - y * 0.7f));
            if (inside < 0f) return 0f;
            if (inside < 0.22f) return 0.3f;                            // its edge
            return y - x > 0.1f ? 1f : 0.6f;                            // lit from the top left
        }, 20, true);
        Tex("gx_streak", 32, 8, (x, y) => (1f - Mathf.Abs(y) * 1.5f) * (1f - Mathf.Abs(x)) * 2f, 3);
    }

    // ------------------------------------------------------------------ materials
    private static Material Mat(string tex, bool additive)
    {
        string path = $"{Root}/Tex/{tex}{(additive ? "_add" : "")}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Tex/{tex}.png"));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ particle systems
    private static GameObject _root;

    private static void Begin(string name, bool loop, float seconds)
    {
        _root = new GameObject(name);
        var system = _root.AddComponent<ParticleSystem>(); // the root only keeps time, and ends a burst
        var main = system.main;
        main.duration = seconds;
        main.loop = loop;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.stopAction = loop ? ParticleSystemStopAction.None : ParticleSystemStopAction.Destroy;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        _root.GetComponent<ParticleSystemRenderer>().enabled = false;
    }

    private static void End(string folder)
    {
        Directory.CreateDirectory($"{Root}/{folder}");
        PrefabUtility.SaveAsPrefabAsset(_root, $"{Root}/{folder}/{_root.name}.prefab");
        Object.DestroyImmediate(_root);
    }

    private static Module.MinMaxCurve Range(float a, float b) => new Module.MinMaxCurve(a, b);

    /// <summary>One system under the root. rate &lt; 0 is a burst of that many, at <paramref name="delay"/>.</summary>
    private static ParticleSystem Add(string name, string tex, bool additive, Color from, Color to, float lifeMin, float lifeMax,
        float sizeMin, float sizeMax, float rate, float y = 0f, float delay = 0f, float alpha = 1f)
    {
        if (additive) alpha *= 0.7f; // the bloom adds plenty
        var parentMain = _root.GetComponent<ParticleSystem>().main;
        var go = new GameObject(name);
        go.transform.SetParent(_root.transform, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        var system = go.AddComponent<ParticleSystem>();
        var main = system.main;
        main.duration = parentMain.duration;
        main.loop = parentMain.loop;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = Range(lifeMin, lifeMax);
        main.startSize = Range(sizeMin, sizeMax);
        main.startSpeed = 0f;
        main.startColor = new Module.MinMaxGradient(from, to);
        main.maxParticles = 300;
        main.playOnAwake = true;

        var emission = system.emission;
        if (rate < 0f)
        {
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new Module.Burst(delay, (short)-rate) });
        }
        else emission.rateOverTime = rate;

        var shape = system.shape;
        shape.enabled = false;

        // In fast, out slow.
        var colour = system.colorOverLifetime;
        colour.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.12f), new GradientAlphaKey(alpha, 0.55f), new GradientAlphaKey(0f, 1f) });
        colour.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Mat(tex, additive);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.maxParticleSize = 3f; // the camera sits close: the default halves anything tall
        return system;
    }

    private static ParticleSystem Circle(this ParticleSystem system, float radius, bool edge)
    {
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = edge ? 0f : 1f;
        shape.rotation = new Vector3(90f, 0f, 0f); // flat on the floor
        return system;
    }

    // A quad lying on the floor, as a mesh: a billboard this big is shrunk to fit the screen (maxParticleSize), a mesh isn't.
    private static Mesh FlatQuad()
    {
        string path = $"{Root}/Tex/gx_flat.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
            uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
        mesh.RecalculateNormals();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static ParticleSystem Flat(this ParticleSystem system)
    {
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = FlatQuad();
        renderer.alignment = ParticleSystemRenderSpace.World;
        system.transform.localPosition += Vector3.up * 0.08f; // clear of the floor's raised slabs
        return system;
    }

    /// <summary>Standing up from its base, <paramref name="width"/> by its start size tall.</summary>
    private static ParticleSystem Standing(this ParticleSystem system, float width, float heightMin, float heightMax)
    {
        var main = system.main;
        main.startSize3D = true;
        main.startSizeX = width;
        main.startSizeY = Range(heightMin, heightMax);
        main.startSizeZ = 1f;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
        renderer.pivot = new Vector3(0f, 0.5f, 0f);
        return system;
    }

    private static ParticleSystem Grow(this ParticleSystem system, float from, float to, float popAt = -1f)
    {
        var size = system.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve curve = popAt < 0f ? AnimationCurve.EaseInOut(0f, from, 1f, to)
            : new AnimationCurve(new Keyframe(0f, from), new Keyframe(popAt, to), new Keyframe(0.7f, to), new Keyframe(1f, from));
        size.size = new Module.MinMaxCurve(1f, curve);
        return system;
    }

    private static ParticleSystem Move(this ParticleSystem system, float upMin, float upMax, float radial = 0f, float orbit = 0f, float gravity = 0f)
    {
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = Range(0f, 0f);
        velocity.z = Range(0f, 0f);
        velocity.y = Range(upMin, upMax);
        velocity.radial = Range(radial * 0.7f, radial);
        velocity.orbitalX = Range(0f, 0f);
        velocity.orbitalZ = Range(0f, 0f);
        velocity.orbitalY = Range(orbit, orbit);
        var main = system.main;
        main.gravityModifier = gravity;
        return system;
    }

    private static ParticleSystem Spin(this ParticleSystem system)
    {
        var main = system.main;
        main.startRotation = Range(0f, Mathf.PI * 2f);
        var rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = Range(-3f, 3f);
        return system;
    }

    private static ParticleSystem Stretch(this ParticleSystem system, float length)
    {
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0f;
        renderer.lengthScale = length;
        return system;
    }

    private static ParticleSystem Repeat(this ParticleSystem system, int count, int times, float gap)
    {
        var emission = system.emission;
        emission.SetBursts(new[] { new Module.Burst(0f, (short)count, (short)count, times, gap) });
        return system;
    }

    private static void Glow(Color colour, float range, float intensity, float seconds)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(_root.transform, false);
        go.transform.localPosition = Vector3.up;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = colour;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        if (seconds > 0f) go.AddComponent<FxLightFade>().Seconds = seconds;
    }

    // ------------------------------------------------------------------ Siege (drawn 4 m in radius)
    [MenuItem("Tools/Gauntlet FX/Build Siege")]
    public static void Siege()
    {
        Textures();
        const float R = 4f;

        Begin("Siege_Fire_Field", true, 0.6f);
        Add("Pulse", "gx_ring", true, Fire, FireHot, 0.6f, 0.6f, R * 2f, R * 2f, 1f / 0.6f, 0.06f).Flat().Grow(0.1f, 1f);
        Add("Flames", "gx_flame", true, Fire, FireHot, 0.4f, 0.7f, 0.35f, 0.7f, 80f).Circle(R, true).Move(1.2f, 2.2f);
        Add("Embers", "gx_glow", true, FireHot, Fire, 0.6f, 1f, 0.08f, 0.16f, 20f, 0.2f).Circle(R, false).Move(1.5f, 3f);
        End("Siege");

        Begin("Siege_Ice_Field", true, 1f);
        Add("Rim", "gx_ring", true, Ice, Ice, 1f, 1f, R * 2f, R * 2f, 2f, 0.06f, 0f, 0.4f).Flat();
        Add("Mist", "gx_puff", false, IcePale, Ice, 1.2f, 1.8f, 1.2f, 2f, 20f, 0.3f, 0f, 0.4f).Circle(R, false).Move(0.05f, 0.25f, 0f, 0.3f).Spin();
        Add("Flakes", "gx_glow", true, IcePale, Color.white, 1.2f, 1.6f, 0.05f, 0.1f, 60f, 2.2f).Circle(R, false).Move(-1.4f, -0.8f, 0f, 0.5f);
        End("Siege");

        Begin("Siege_Wind_Field", true, 1f);
        Add("Draw In", "gx_ring", true, Wind, WindPale, 0.8f, 0.8f, R * 2f, R * 2f, 1.5f, 0.06f, 0f, 0.45f).Flat().Grow(1f, 0.1f);
        Add("Streaks Low", "gx_streak", true, Wind, Wind, 0.7f, 1f, 0.12f, 0.22f, 26f, 0.5f, 0f, 0.7f).Circle(R, true).Move(0f, 0.3f, -3.4f, 2.2f).Stretch(6f);
        Add("Streaks High", "gx_streak", true, WindPale, Wind, 0.7f, 1f, 0.1f, 0.18f, 16f, 1.4f, 0f, 0.6f).Circle(R * 0.8f, true).Move(0f, 0.3f, -2.6f, 2.6f).Stretch(6f);
        End("Siege");

        Begin("Siege_Earth_Field", true, 1f);
        Add("Rim", "gx_ring", false, Earth, Earth, 1f, 1f, R * 2f, R * 2f, 2f, 0.06f, 0f, 0.8f).Flat();
        Add("Pebbles", "gx_rock", false, Earth, EarthDark, 0.9f, 1.4f, 0.22f, 0.45f, 24f, 0.1f).Circle(3f, false).Move(0.7f, 1.7f).Spin();
        Add("Dust", "gx_puff", false, Earth, EarthDark, 1f, 1.4f, 0.7f, 1.1f, 7f, 0.25f, 0f, 0.2f).Circle(1.5f, true).Move(0.1f, 0.3f, 0.4f).Spin();
        End("Siege");

        Begin("Siege_Lightning_Field", true, 1f);
        Add("Rim", "gx_ring", true, Bolt, BoltPale, 0.5f, 0.5f, R * 2f, R * 2f, 4f, 0.06f, 0f, 0.5f).Flat();
        Add("Arcs", "gx_bolt", true, BoltPale, Bolt, 0.08f, 0.14f, 1f, 1f, 11f).Circle(R, false).Standing(0.45f, 1.2f, 2.2f);
        Add("Sparks", "gx_glow", true, BoltPale, Bolt, 0.15f, 0.3f, 0.08f, 0.18f, 26f, 0.3f).Circle(R, false).Move(-1f, 2f, 1.5f);
        End("Siege");

        Begin("Siege_Fire_Wave", false, 1.2f);
        Add("Wave", "gx_ring", true, FireHot, Fire, 0.45f, 0.45f, R * 2.2f, R * 2.2f, -1f, 0.08f).Flat().Grow(0.15f, 1f);
        Add("Wave After", "gx_ring", true, Fire, Fire, 0.5f, 0.5f, R * 2.2f, R * 2.2f, -1f, 0.08f, 0.1f, 0.6f).Flat().Grow(0.1f, 1f);
        Add("Flash", "gx_glow", true, FireHot, FireHot, 0.22f, 0.22f, R * 1.6f, R * 1.6f, -1f, 0.1f).Flat();
        Add("Flames", "gx_flame", true, Fire, FireHot, 0.35f, 0.55f, 0.6f, 1.2f, -70f).Circle(0.6f, false).Move(0.5f, 2f, R / 0.45f);
        Add("Embers", "gx_glow", true, FireHot, Fire, 0.6f, 1.1f, 0.08f, 0.18f, -40f, 0.3f).Circle(R * 0.8f, false).Move(2f, 5f, 2f);
        Glow(Fire, 9f, 6f, 0.5f);
        End("Siege");

        Begin("Siege_Ice_Spikes", false, 1.4f);
        Add("Frost Ring", "gx_ring", true, IcePale, Ice, 0.4f, 0.4f, R * 2.1f, R * 2.1f, -1f, 0.08f).Flat().Grow(0.2f, 1f);
        Add("Spikes Outer", "gx_shard", false, IcePale, new Color(0.3f, 0.6f, 1f), 0.9f, 1.1f, 1f, 1f, -18f).Circle(R * 0.82f, true).Standing(0.75f, 2f, 3f).Grow(0f, 1f, 0.14f);
        Add("Spikes Inner", "gx_shard", false, IcePale, Ice, 0.8f, 1f, 1f, 1f, -10f, 0f, 0.07f).Circle(R * 0.45f, true).Standing(0.55f, 1.2f, 1.9f).Grow(0f, 1f, 0.14f);
        Add("Flakes", "gx_glow", true, IcePale, Color.white, 0.6f, 1.1f, 0.08f, 0.16f, -50f, 0.4f).Circle(R * 0.9f, false).Move(1f, 3.5f, 1.5f, 0f, 1f);
        Add("Mist", "gx_puff", false, IcePale, Ice, 0.8f, 1.2f, 1.4f, 2.2f, -10f, 0.3f, 0f, 0.3f).Circle(R * 0.8f, false).Move(0.1f, 0.4f, 1f).Spin();
        Glow(Ice, 9f, 5f, 0.6f);
        End("Siege");

        Begin("Siege_Wind_Blast", false, 1f);
        Add("Blast", "gx_ring", true, WindPale, Wind, 0.3f, 0.3f, R * 2.4f, R * 2.4f, -1f, 0.08f).Flat().Grow(0.1f, 1f);
        Add("Blast High", "gx_ring", true, Wind, WindPale, 0.36f, 0.36f, R * 2f, R * 2f, -1f, 1f, 0.04f, 0.6f).Flat().Grow(0.1f, 1f);
        Add("Streaks", "gx_streak", true, WindPale, Wind, 0.25f, 0.4f, 0.15f, 0.3f, -45f, 0.8f, 0f, 0.7f).Circle(0.8f, false).Move(-0.5f, 1.5f, R / 0.3f).Stretch(5f);
        Add("Gusts", "gx_puff", false, WindPale, Wind, 0.5f, 0.8f, 0.8f, 1.3f, -12f, 0.5f, 0f, 0.25f).Circle(1f, false).Move(0.2f, 0.8f, R / 0.7f).Spin();
        End("Siege");

        Begin("Siege_Earth_Quake", false, 1.4f);
        Add("Shock", "gx_ring", false, Earth, EarthDark, 0.45f, 0.45f, R * 2.2f, R * 2.2f, -1f, 0.08f).Flat().Grow(0.15f, 1f);
        Add("Slabs", "gx_shard", false, Earth, EarthDark, 0.8f, 1f, 1f, 1f, -12f).Circle(R * 0.65f, true).Standing(1.1f, 0.9f, 1.6f).Grow(0f, 1f, 0.12f);
        Add("Rocks", "gx_rock", false, Earth, EarthDark, 0.7f, 1.1f, 0.25f, 0.55f, -36f, 0.1f).Circle(R * 0.9f, false).Move(4f, 7.5f, 1f, 0f, 2.2f).Spin();
        Add("Dust", "gx_puff", false, Earth, EarthDark, 0.8f, 1.3f, 0.8f, 1.5f, -16f, 0.3f, 0f, 0.25f).Circle(R * 0.9f, false).Move(0.3f, 0.9f, 0.8f).Spin();
        End("Siege");

        Begin("Siege_Lightning_Storm", false, 1.6f);
        Add("Cloud", "gx_puff", false, new Color(0.25f, 0.24f, 0.36f), new Color(0.4f, 0.38f, 0.5f), 1.2f, 1.5f, 3f, 4.5f, -12f, 6.5f, 0f, 0.6f).Circle(R * 0.8f, false).Move(0f, 0f, 0f, 0.5f).Spin();
        Add("Bolts", "gx_bolt", true, BoltPale, Bolt, 0.1f, 0.16f, 1f, 1f, -1f).Circle(R * 0.85f, false).Standing(0.8f, 6.5f, 6.5f).Repeat(5, 4, 0.3f);
        Add("Flash", "gx_glow", true, BoltPale, Bolt, 0.14f, 0.14f, R * 2f, R * 2f, -1f, 0.1f, 0f, 0.7f).Flat().Repeat(1, 4, 0.3f);
        Add("Strike Ring", "gx_ring", true, Bolt, BoltPale, 0.25f, 0.25f, R * 2.1f, R * 2.1f, -1f, 0.08f).Flat().Grow(0.3f, 1f).Repeat(1, 4, 0.3f);
        Add("Sparks", "gx_glow", true, BoltPale, Bolt, 0.25f, 0.5f, 0.08f, 0.2f, -1f, 0.2f).Circle(R * 0.85f, false).Move(1f, 5f, 2f, 0f, 1.5f).Repeat(18, 4, 0.3f);
        Glow(Bolt, 11f, 7f, 1.2f);
        End("Siege");

        Begin("Siege_Earth_Shield", true, 2f);
        Add("Stones", "gx_rock", false, Earth, EarthDark, 2f, 2f, 0.3f, 0.42f, 3f, 0.2f).Circle(0.95f, true).Move(-0.1f, 0.1f, 0f, 2.6f).Spin();
        Add("Ward", "gx_ring", false, Earth, Earth, 1f, 1f, 2.2f, 2.2f, 2f, -0.85f, 0f, 0.6f).Flat();
        End("Siege");

        Begin("Siege_Earth_Shield_Break", false, 0.8f);
        Add("Stones", "gx_rock", false, Earth, EarthDark, 0.4f, 0.6f, 0.25f, 0.45f, -18f, 0.2f).Circle(0.9f, true).Move(0.5f, 3f, 6f, 0f, 1.5f).Spin();
        Add("Dust", "gx_puff", false, Earth, EarthDark, 0.5f, 0.7f, 1f, 1.6f, -6f, 0.2f, 0f, 0.4f).Circle(0.6f, false).Move(0.2f, 0.6f, 1.5f).Spin();
        End("Siege");

        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet FX: Siege built");
    }

    // ------------------------------------------------------------------ more ways to send them out
    /// <summary>Out of a cone, at a speed. It points along the root's forward; <paramref name="back"/>, behind it.</summary>
    private static ParticleSystem Cone(this ParticleSystem system, float angle, float radius, float speedMin, float speedMax, bool back = false)
    {
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = radius;
        shape.rotation = new Vector3(0f, back ? 180f : 0f, 0f);
        var main = system.main;
        main.startSpeed = Range(speedMin, speedMax);
        return system;
    }

    private static ParticleSystem Sphere(this ParticleSystem system, float radius, float speedMin, float speedMax, float gravity = 0f)
    {
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        var main = system.main;
        main.startSpeed = Range(speedMin, speedMax);
        main.gravityModifier = gravity;
        return system;
    }

    /// <summary>Left where they were let go, not carried along with what the effect is on.</summary>
    private static ParticleSystem World(this ParticleSystem system)
    {
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        return system;
    }

    private static ParticleSystem At(this ParticleSystem system, float x, float y, float z)
    {
        system.transform.localPosition = new Vector3(x, y, z);
        return system;
    }

    private static readonly Color Comet = new Color(0.55f, 0.49f, 1f), CometPale = new Color(0.85f, 0.83f, 1f);
    private static readonly Color Chain = new Color(0.29f, 0.88f, 0.54f), ChainPale = new Color(0.8f, 1f, 0.88f);
    private static readonly Color Blood = new Color(0.9f, 0.12f, 0.2f), BloodDark = new Color(0.5f, 0.04f, 0.1f);
    private static readonly Color IceDeep = new Color(0.3f, 0.6f, 1f);
    private static readonly Color EarthLit = new Color(1f, 0.8f, 0.45f);

    private static (string name, Color main, Color pale)[] Elements(Color own, Color ownPale) => new[]
    {
        ("Physical", own, ownPale), ("Fire", Fire, FireHot), ("Ice", Ice, IcePale), ("Wind", Wind, WindPale), ("Earth", Earth, EarthDark), ("Lightning", Bolt, BoltPale),
    };

    // ------------------------------------------------------------------ Comet
    [MenuItem("Tools/Gauntlet FX/Build Comet")]
    public static void BuildComet()
    {
        Textures();
        foreach ((string name, Color main, Color pale) in Elements(Comet, CometPale))
        {
            // Behind him as he goes: lines of speed, and the light he leaves.
            Begin($"Comet_{name}_Trail", true, 0.3f);
            Add("Streaks", "gx_streak", true, main, pale, 0.2f, 0.35f, 0.1f, 0.2f, 150f, 1f).Cone(14f, 0.55f, 7f, 14f, true).Stretch(9f).World();
            Add("Afterglow", "gx_glow", true, main, main, 0.14f, 0.2f, 1.3f, 1.8f, 34f, 1f, 0f, 0.3f).World();
            Add("Motes", "gx_glow", true, pale, main, 0.3f, 0.5f, 0.08f, 0.2f, 70f, 1f).Cone(25f, 0.6f, 1f, 4f, true).World();
            if (name == "Fire") Add("Flames", "gx_flame", true, Fire, FireHot, 0.3f, 0.5f, 0.35f, 0.7f, 60f, 0.3f).Circle(0.5f, false).Move(1f, 2.5f).World();
            if (name == "Ice") Add("Splinters", "gx_shard", false, IcePale, IceDeep, 0.3f, 0.5f, 0.15f, 0.3f, 40f, 1f).Cone(25f, 0.5f, 1f, 3f, true).Spin().World();
            if (name == "Wind") Add("Gusts", "gx_puff", false, WindPale, Wind, 0.4f, 0.6f, 0.6f, 1.1f, 26f, 0.8f, 0f, 0.25f).Cone(20f, 0.5f, 1f, 3f, true).Spin().World();
            if (name == "Earth") Add("Rubble", "gx_rock", false, Earth, EarthDark, 0.4f, 0.7f, 0.15f, 0.35f, 40f, 0.3f).Circle(0.6f, false).Move(1f, 3f, 1f, 0f, 2f).Spin().World();
            if (name == "Lightning") Add("Arcs", "gx_bolt", true, BoltPale, Bolt, 0.06f, 0.1f, 1f, 1f, 30f, 0.1f).Circle(0.7f, false).Standing(0.35f, 1.2f, 2f).World();
            End("Comet");

            // Where it lands on an enemy.
            Begin($"Comet_{name}_Hit", false, 0.6f);
            Add("Flash", "gx_glow", true, pale, main, 0.12f, 0.12f, 2.2f, 2.2f, -1f, 0f, 0f, 0.8f);
            Add("Burst", "gx_streak", true, pale, main, 0.14f, 0.26f, 0.12f, 0.24f, -26f).Sphere(0.2f, 9f, 17f).Stretch(7f);
            Add("Sparks", "gx_glow", true, main, pale, 0.3f, 0.5f, 0.08f, 0.18f, -16f).Sphere(0.3f, 2f, 6f, 1f);
            Glow(main, 6f, 5f, 0.3f);
            End("Comet");
        }

        // Fire: a patch of the ground he crossed, burning for three seconds.
        Begin("Comet_Fire_Patch", false, 3f);
        Add("Scorch", "gx_glow", true, Fire, Fire, 0.8f, 1.1f, 2.2f, 2.8f, 2.5f, 0.06f, 0f, 0.35f).Flat();
        Add("Flames", "gx_flame", true, Fire, FireHot, 0.4f, 0.7f, 0.35f, 0.75f, 26f).Circle(0.8f, false).Move(1f, 2.2f);
        Add("Embers", "gx_glow", true, FireHot, Fire, 0.6f, 1f, 0.06f, 0.14f, 10f, 0.2f).Circle(0.8f, false).Move(1.5f, 3f);
        End("Comet");

        // Ice: the mirage beside him.
        Begin("Comet_Ice_Mirage", true, 0.3f);
        Add("Figure", "gx_shard", true, IcePale, Ice, 0.1f, 0.14f, 1f, 1f, 50f, 0f, 0f, 1f).At(0f, -0.9f, 0f).Standing(0.75f, 1.8f, 2f);
        Add("Wake", "gx_streak", true, IcePale, Ice, 0.2f, 0.35f, 0.1f, 0.2f, 120f, 0.1f).Cone(14f, 0.5f, 6f, 12f, true).Stretch(9f).World();
        Add("Core", "gx_glow", true, Ice, IcePale, 0.12f, 0.16f, 1.4f, 1.8f, 30f, 0f, 0f, 0.6f).At(0f, 0.1f, 0f).World();
        Add("Frost", "gx_glow", true, IcePale, Color.white, 0.4f, 0.7f, 0.06f, 0.12f, 80f).Sphere(0.4f, 0.2f, 1f).World();
        End("Comet");

        // Earth: the wall he goes in behind.
        Begin("Comet_Earth_Wall", true, 0.3f);
        Add("Slabs", "gx_shard", false, EarthLit, Earth, 0.2f, 0.26f, 1f, 1f, 40f).At(0f, -0.95f, 1.5f).Circle(1.1f, false).Standing(1.5f, 2.3f, 3f);
        Add("Glare", "gx_glow", true, EarthLit, Fire, 0.12f, 0.16f, 2f, 2.4f, 30f, 0f, 0f, 0.3f).At(0f, 0.3f, 1.6f);
        Add("Edge", "gx_ring", true, EarthLit, EarthLit, 0.15f, 0.2f, 3.4f, 3.4f, 20f, 0f, 0f, 0.8f).At(0f, -0.9f, 1.5f).Flat();
        Add("Plough", "gx_streak", true, EarthLit, Earth, 0.2f, 0.3f, 0.12f, 0.22f, 80f).At(0f, 0.2f, 1.5f).Cone(40f, 1f, 5f, 10f, true).Stretch(7f).World();
        Add("Rubble", "gx_rock", false, EarthLit, Earth, 0.4f, 0.6f, 0.2f, 0.45f, 50f).At(0f, -0.4f, 1.5f).Sphere(0.6f, 1f, 3f, 2f).Spin().World();
        Add("Dust", "gx_puff", false, Earth, EarthDark, 0.4f, 0.6f, 0.7f, 1.1f, 14f, 0f, 0f, 0.25f).At(0f, -0.7f, 0.8f).Spin().World();
        End("Comet");

        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet FX: Comet built");
    }

    // ------------------------------------------------------------------ Tether: on the enemy caught, for a second or so
    [MenuItem("Tools/Gauntlet FX/Build Tether")]
    public static void BuildTether()
    {
        Textures();
        Begin("Tether_Physical_Catch", false, 1f);
        Add("Bind Low", "gx_ring", true, Chain, ChainPale, 0.3f, 0.3f, 2.6f, 2.6f, -1f, 0.2f).Flat().Grow(1f, 0.3f);
        Add("Bind High", "gx_ring", true, ChainPale, Chain, 0.3f, 0.3f, 2.6f, 2.6f, -1f, 1.2f, 0.04f).Flat().Grow(1f, 0.3f);
        Add("Links", "gx_rock", false, new Color(0.75f, 0.8f, 0.78f), new Color(0.45f, 0.5f, 0.48f), 0.4f, 0.6f, 0.1f, 0.18f, -14f, 1f).Sphere(0.4f, 2f, 5f, 1.5f).Spin();
        Add("Sparks", "gx_glow", true, ChainPale, Chain, 0.25f, 0.45f, 0.07f, 0.16f, -18f, 1f).Sphere(0.4f, 2f, 6f);
        Glow(Chain, 5f, 4f, 0.4f);
        End("Tether");

        // At his own fist, as the chain bites.
        Begin("Tether_Grip", false, 0.5f);
        Add("Flash", "gx_glow", true, ChainPale, Chain, 0.12f, 0.12f, 1.3f, 1.3f, -1f, 0f, 0f, 0.9f);
        Add("Sparks", "gx_streak", true, ChainPale, Chain, 0.12f, 0.22f, 0.08f, 0.16f, -18f).Sphere(0.1f, 6f, 12f).Stretch(6f);
        Add("Links", "gx_rock", false, new Color(0.75f, 0.8f, 0.78f), new Color(0.45f, 0.5f, 0.48f), 0.3f, 0.5f, 0.07f, 0.13f, -8f).Sphere(0.1f, 2f, 4f, 1.5f).Spin();
        Glow(Chain, 4f, 4f, 0.25f);
        End("Tether");

        Begin("Tether_Fire_Catch", false, 1.2f);
        Add("Blaze", "gx_flame", true, Fire, FireHot, 0.35f, 0.6f, 0.45f, 0.9f, 55f, 0.1f).Circle(0.55f, false).Move(1.5f, 3.2f);
        Add("Embers", "gx_glow", true, FireHot, Fire, 0.5f, 0.9f, 0.07f, 0.15f, 30f, 0.5f).Circle(0.6f, false).Move(2f, 4f, 0.6f);
        Add("Flash", "gx_glow", true, FireHot, Fire, 0.15f, 0.15f, 2.4f, 2.4f, -1f, 1f, 0f, 0.7f);
        Glow(Fire, 6f, 5f, 1.2f);
        End("Tether");

        Begin("Tether_Ice_Catch", false, 1.6f);
        Add("Blizzard", "gx_glow", true, IcePale, Color.white, 0.5f, 0.9f, 0.06f, 0.13f, 110f, 0.3f).Circle(1f, true).Move(0.6f, 1.8f, -0.3f, 5f);
        Add("Squall", "gx_streak", true, IcePale, Ice, 0.4f, 0.6f, 0.08f, 0.14f, 30f, 0.9f, 0f, 0.6f).Circle(0.95f, true).Move(0f, 0.6f, 0f, 6f).Stretch(5f);
        Add("Rime", "gx_puff", false, IcePale, Ice, 0.7f, 1f, 0.9f, 1.4f, 10f, 0.4f, 0f, 0.3f).Circle(0.5f, false).Move(0.1f, 0.4f, 0f, 1f).Spin();
        Add("Ice", "gx_shard", false, IcePale, IceDeep, 1.2f, 1.4f, 1f, 1f, -7f).Circle(0.75f, true).Standing(0.4f, 0.8f, 1.3f).Grow(0f, 1f, 0.1f);
        Glow(Ice, 5f, 4f, 1.4f);
        End("Tether");

        Begin("Tether_Wind_Catch", false, 1.1f);
        Add("Cloud", "gx_puff", false, WindPale, Wind, 0.6f, 0.9f, 0.8f, 1.3f, 22f, 0.6f, 0f, 0.35f).Circle(0.8f, true).Move(0.2f, 0.9f, 0f, 3.5f).Spin();
        Add("Whirl", "gx_streak", true, Wind, WindPale, 0.4f, 0.6f, 0.08f, 0.14f, 40f, 0.5f, 0f, 0.7f).Circle(0.9f, true).Move(0.5f, 1.6f, 0f, 7f).Stretch(5f);
        Add("Gust", "gx_ring", true, WindPale, Wind, 0.3f, 0.3f, 2.4f, 2.4f, -1f, 0.1f, 0f, 0.6f).Flat().Grow(0.2f, 1f);
        End("Tether");

        Begin("Tether_Earth_Catch", false, 1.2f);
        Add("Spikes", "gx_shard", false, Earth, EarthDark, 0.9f, 1.1f, 1f, 1f, -9f).Circle(1f, true).Standing(0.5f, 1.1f, 1.8f).Grow(0f, 1f, 0.12f);
        Add("Rocks", "gx_rock", false, Earth, EarthDark, 0.5f, 0.8f, 0.15f, 0.35f, -18f, 0.1f).Circle(1f, false).Move(3f, 5.5f, 1f, 0f, 2.2f).Spin();
        Add("Dust", "gx_puff", false, Earth, EarthDark, 0.6f, 0.9f, 0.8f, 1.2f, -8f, 0.2f, 0f, 0.25f).Circle(0.9f, false).Move(0.2f, 0.6f, 0.6f).Spin();
        Add("Crack", "gx_ring", false, EarthDark, Earth, 0.4f, 0.4f, 2.6f, 2.6f, -1f, 0.05f).Flat().Grow(0.2f, 1f);
        End("Tether");

        Begin("Tether_Lightning_Catch", false, 1f);
        Add("Bolts", "gx_bolt", true, BoltPale, Bolt, 0.07f, 0.11f, 1f, 1f, -1f).Circle(0.5f, false).Standing(0.5f, 2.4f, 3f).Repeat(2, 5, 0.09f);
        Add("Sparks", "gx_glow", true, BoltPale, Bolt, 0.2f, 0.4f, 0.07f, 0.16f, -1f, 1f).Sphere(0.4f, 2f, 7f, 1f).Repeat(8, 5, 0.09f);
        Add("Flash", "gx_glow", true, BoltPale, Bolt, 0.1f, 0.1f, 2.2f, 2.2f, -1f, 1f, 0f, 0.6f).Repeat(1, 5, 0.09f);
        Glow(Bolt, 6f, 6f, 0.6f);
        End("Tether");

        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet FX: Tether built");
    }

    // ------------------------------------------------------------------ Bloodbound
    [MenuItem("Tools/Gauntlet FX/Build Bloodbound")]
    public static void BuildBlood()
    {
        Textures();
        // Fire: alight himself (round his middle)...
        Begin("Blood_Fire_Burn", true, 1f);
        Add("Flames", "gx_flame", true, Blood, Fire, 0.3f, 0.5f, 0.2f, 0.4f, 18f, -0.3f).Circle(0.32f, true).Move(0.8f, 1.8f);
        Add("Embers", "gx_glow", true, Fire, Blood, 0.4f, 0.7f, 0.05f, 0.1f, 12f).Circle(0.35f, false).Move(1f, 2.2f);
        End("Blood");

        // ...and berserk: the fire round him (on the floor, 3 m out).
        Begin("Blood_Fire_Berserk", true, 1f);
        Add("Pulse", "gx_ring", true, Blood, Fire, 0.7f, 0.7f, 6f, 6f, 1.6f, 0.06f, 0f, 0.8f).Flat().Grow(0.2f, 1f);
        Add("Rim", "gx_flame", true, Blood, Fire, 0.4f, 0.7f, 0.35f, 0.7f, 60f).Circle(3f, true).Move(1.2f, 2.4f);
        Add("Rage", "gx_streak", true, Blood, BloodDark, 0.3f, 0.5f, 0.07f, 0.12f, 30f, 0.2f).Circle(0.5f, true).Move(3f, 5f).Stretch(5f);
        Add("Embers", "gx_glow", true, Fire, Blood, 0.6f, 1f, 0.06f, 0.13f, 26f, 0.2f).Circle(3f, false).Move(1.5f, 3f);
        Glow(Blood, 6f, 3f, 0f);
        End("Blood");

        // Ice: the shell of frozen blood round him...
        Begin("Blood_Ice_Shell", true, 2f);
        Add("Plates", "gx_shard", false, IcePale, new Color(0.75f, 0.35f, 0.5f), 1.6f, 1.6f, 0.3f, 0.45f, 9f, 0.35f).Circle(0.8f, true).Move(-0.25f, 0.25f, 0f, 2.4f);
        Add("Ward", "gx_ring", true, Ice, new Color(0.9f, 0.4f, 0.55f), 1f, 1f, 2f, 2f, 2f, -0.9f, 0f, 0.5f).Flat();
        Add("Frost", "gx_glow", true, IcePale, Color.white, 0.6f, 1f, 0.05f, 0.1f, 14f).Sphere(0.8f, 0.1f, 0.4f);
        End("Blood");

        // ...and it shattering (on the floor, 3.5 m out).
        Begin("Blood_Ice_Shatter", false, 1.2f);
        Add("Frost Ring", "gx_ring", true, IcePale, Ice, 0.4f, 0.4f, 7f, 7f, -1f, 0.06f).Flat().Grow(0.15f, 1f);
        Add("Shards", "gx_shard", false, IcePale, new Color(0.75f, 0.35f, 0.5f), 0.5f, 0.8f, 0.25f, 0.5f, -26f, 1f).Sphere(0.6f, 5f, 10f, 1.5f).Spin();
        Add("Flakes", "gx_glow", true, IcePale, Color.white, 0.6f, 1f, 0.06f, 0.13f, -40f, 1f).Sphere(0.8f, 2f, 6f, 0.6f);
        Add("Mist", "gx_puff", false, IcePale, Ice, 0.7f, 1f, 1.2f, 1.9f, -10f, 0.4f, 0f, 0.3f).Circle(1.5f, false).Move(0.1f, 0.4f, 1.5f).Spin();
        Glow(Ice, 8f, 5f, 0.5f);
        End("Blood");

        // Earth: a hit taken into the stone.
        Begin("Blood_Earth_Stone", false, 0.8f);
        Add("Chips", "gx_rock", false, Earth, EarthDark, 0.4f, 0.6f, 0.12f, 0.26f, -12f).Sphere(0.5f, 2f, 4f, 2f).Spin();
        Add("Set", "gx_ring", false, Earth, EarthDark, 0.35f, 0.35f, 2.2f, 2.2f, -1f, -0.85f).Flat().Grow(1f, 0.4f);
        End("Blood");

        // Lightning: the stored blood let loose on an enemy.
        Begin("Blood_Lightning_Surge", false, 0.8f);
        Add("Bolt", "gx_bolt", true, Bolt, Blood, 0.1f, 0.14f, 1f, 1f, -1f).At(0f, -1f, 0f).Standing(0.7f, 4f, 4.5f).Repeat(1, 2, 0.1f);
        Add("Flash", "gx_glow", true, Blood, Bolt, 0.14f, 0.14f, 2.6f, 2.6f, -1f, 0f, 0f, 0.7f);
        Add("Sparks", "gx_glow", true, Bolt, Blood, 0.25f, 0.5f, 0.08f, 0.18f, -22f).Sphere(0.3f, 3f, 8f, 1f);
        Add("Drops", "gx_streak", true, Blood, BloodDark, 0.2f, 0.3f, 0.1f, 0.18f, -14f).Sphere(0.2f, 6f, 11f).Stretch(5f);
        Glow(Blood, 6f, 5f, 0.4f);
        End("Blood");

        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet FX: Bloodbound built");
    }

    // ------------------------------------------------------------------ the ring by a hand that counts a cooldown down
    private static Sprite UiSprite(string name, Shape shape)
    {
        string path = $"{Root}/Tex/{name}.png";
        var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(shape((x + 0.5f) / 32f - 1f, (y + 0.5f) / 32f - 1f)) > 0.5f ? 1f : 0f));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    [MenuItem("Tools/Gauntlet FX/Build Cooldown Ring")]
    public static void BuildRing()
    {
        Directory.CreateDirectory(Root + "/Tex");
        Sprite disc = UiSprite("ui_disc", (x, y) => 1.4f - Mathf.Sqrt(x * x + y * y) * 1.5f);          // filled, 0.6 of the way out
        Sprite rim = UiSprite("ui_rim", (x, y) => 1f - Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.82f) / 0.24f); // the line round it

        var root = new GameObject("Hand_Cooldown_Ring", typeof(RectTransform));
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        var group = root.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        var rect = (RectTransform)root.transform;
        rect.sizeDelta = new Vector2(100f, 100f);
        root.transform.localScale = Vector3.one * 0.0022f; // 22 cm across

        UnityEngine.UI.Image Piece(string name, Sprite sprite, Color colour, float size)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
            image.transform.SetParent(root.transform, false);
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }
        Piece("Shade", disc, new Color(0f, 0f, 0f, 0.55f), 100f);
        UnityEngine.UI.Image fill = Piece("Fill", disc, Color.white, 100f);
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        fill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
        fill.fillClockwise = false;
        Piece("Rim", rim, new Color(1f, 0.92f, 0.3f), 100f);

        var ring = root.AddComponent<HandCooldownRing>();
        var so = new SerializedObject(ring);
        so.FindProperty("_fill").objectReferenceValue = fill;
        so.FindProperty("_group").objectReferenceValue = group;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Hand_Cooldown_Ring.prefab");
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet FX: cooldown ring built");
    }
}
