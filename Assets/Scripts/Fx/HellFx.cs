using System.Collections.Generic;
using UnityEngine;

/// <summary>Three colours of fire, hot to cold.</summary>
public struct Hue
{
    public Color Core, Mid, Edge;

    public Hue(Color core, Color mid, Color edge) { Core = core; Mid = mid; Edge = edge; }

    public static readonly Hue Fire = new Hue(new Color(1f, 0.93f, 0.62f), new Color(1f, 0.46f, 0.08f), new Color(0.42f, 0.06f, 0.03f));
    public static readonly Hue Hell = new Hue(new Color(1f, 0.78f, 0.86f), new Color(0.95f, 0.13f, 0.4f), new Color(0.24f, 0.02f, 0.2f));
    public static readonly Hue Rage = new Hue(new Color(1f, 0.86f, 0.5f), new Color(1f, 0.2f, 0.05f), new Color(0.36f, 0.02f, 0.03f));
    public static readonly Hue Gold = new Hue(new Color(1f, 0.98f, 0.86f), new Color(1f, 0.76f, 0.3f), new Color(0.5f, 0.25f, 0.06f));
    public static readonly Hue Soot = new Hue(new Color(0.2f, 0.12f, 0.1f), new Color(0.09f, 0.06f, 0.06f), new Color(0.03f, 0.02f, 0.02f));
    public static readonly Hue Dust = new Hue(new Color(0.36f, 0.26f, 0.17f), new Color(0.24f, 0.165f, 0.105f), new Color(0.12f, 0.08f, 0.05f));

    public static Hue From(Color c) => new Hue(Color.Lerp(c, Color.white, 0.7f), c, new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f));
}

/// <summary>
/// What the hellfire effects are made of (Brutus's, <see cref="BrutusFx"/>; the Guard gauntlet's, <see cref="GuardFx"/>):
/// shapes cut out of burning noise (<see cref="FxPiece"/>, on the meshes here), sprays of embers, flame, smoke and broken
/// rock, and ribbons. Everything's made in code, from the shaders in Resources/HellFx; the meshes, textures and materials
/// are made the first time they're wanted and kept.
/// </summary>
public static class HellFx
{
    // ---------------- Shaders and materials
    private static readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>();
    private static readonly Dictionary<(string, Hue), Material> Materials = new Dictionary<(string, Hue), Material>();

    public static Shader Load(string name)
    {
        if (!Shaders.TryGetValue(name, out Shader shader) || shader == null) Shaders[name] = shader = Resources.Load<Shader>("HellFx/" + name);
        return shader;
    }

    /// <summary>A new material of one of the shaders, in these colours.</summary>
    public static Material NewMaterial(string shader, Hue hue)
    {
        var material = new Material(Load(shader));
        material.SetColor("_Core", hue.Core);
        material.SetColor("_Mid", hue.Mid);
        material.SetColor("_Edge", hue.Edge);
        return material;
    }

    private static Material Shared(string key, string shader, Hue hue, System.Action<Material> set = null)
    {
        if (Materials.TryGetValue((key, hue), out Material material) && material != null) return material;
        material = NewMaterial(shader, hue);
        set?.Invoke(material);
        Materials[(key, hue)] = material;
        return material;
    }

    private static Material _piece;
    internal static Material PieceMaterial => _piece != null ? _piece : _piece = new Material(Load("HellFx"));

    // ---------------- Shapes
    /// <summary>A burning shape. It grows from one size to another while it's eaten away; set what else it does on the piece.</summary>
    public static FxPiece Piece(Mesh mesh, Vector3 at, Quaternion turn, Hue hue, float seconds, Vector3 from, Vector3 to)
    {
        var go = new GameObject("HellFx", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetPositionAndRotation(at, turn);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var view = go.GetComponent<MeshRenderer>();
        view.sharedMaterial = PieceMaterial;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        var piece = go.AddComponent<FxPiece>();
        piece.Hue = hue;
        piece.Seconds = seconds;
        piece.From = from;
        piece.To = to;
        return piece;
    }

    public static FxPiece Piece(Mesh mesh, Vector3 at, Quaternion turn, Hue hue, float seconds, float from, float to) =>
        Piece(mesh, at, turn, hue, seconds, Vector3.one * from, Vector3.one * to);

    /// <summary>A ring of fire racing out over the floor.</summary>
    public static FxPiece GroundRing(Vector3 at, float from, float to, Hue hue, float seconds, float inner = 0.7f)
    {
        FxPiece ring = Piece(Ring(inner), at + Vector3.up * 0.04f, Quaternion.identity, hue, seconds, from, to);
        ring.Cells = new Vector2(28f, 2f);
        ring.Flow = new Vector2(0f, -3f);
        ring.Fade = new Vector3(0.75f, 0.25f, 0f);
        return ring;
    }

    /// <summary>A crown of flames standing up off the floor.</summary>
    public static FxPiece Crown(Vector3 at, float from, float to, float height, Hue hue, float seconds, float flare = 1.2f)
    {
        FxPiece crown = Piece(Band(flare), at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), hue, seconds,
            new Vector3(from, height * 0.4f, from), new Vector3(to, height, to));
        crown.Cells = new Vector2(22f, 2.5f);
        crown.Flow = new Vector2(0f, -4f);
        crown.Fade = new Vector3(0.02f, 0.95f, 0f);
        return crown;
    }

    /// <summary>A spray of splinters of light, turned to the camera.</summary>
    public static FxPiece Splinters(Vector3 at, float size, Hue hue, float seconds = 0.2f)
    {
        FxPiece star = Piece(Star(Random.Range(0, 4)), at, Quaternion.identity, hue, seconds, size * 0.35f, size);
        star.FaceCamera = true;
        star.Roll = Random.Range(0f, 360f);
        star.Cells = new Vector2(3f, 3f);
        star.Fade = new Vector3(0.05f, 0.9f, 0f);
        star.AgeFrom = 0f;
        star.AgePower = 2.2f;
        return star;
    }

    /// <summary>A thin ring in the air: square on to the camera, or facing a way.</summary>
    public static FxPiece AirRing(Vector3 at, float from, float to, Hue hue, float seconds, Vector3? facing = null, float inner = 0.8f)
    {
        Quaternion turn = facing.HasValue && facing.Value.sqrMagnitude > 0.01f ? Quaternion.FromToRotation(Vector3.up, facing.Value) : Quaternion.identity;
        FxPiece ring = Piece(facing.HasValue ? Ring(inner) : Disc(inner), at, turn, hue, seconds, from, to);
        ring.FaceCamera = !facing.HasValue;
        ring.Cells = new Vector2(20f, 2f);
        ring.Flow = new Vector2(0f, -2f);
        ring.Fade = new Vector3(0.5f, 0.5f, 0f);
        return ring;
    }

    /// <summary>Cracks in the floor, glowing, that cool and close up; scorched round about.</summary>
    public static void Fissure(Vector3 floor, float radius, Hue hue, float seconds = 1.8f)
    {
        Quaternion turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        FxPiece scorch = Piece(Ring(0f), floor + Vector3.up * 0.02f, turn, Hue.Soot, seconds * 1.4f, radius * 0.6f, radius * 0.95f);
        scorch.Cells = new Vector2(28f, 7f);
        scorch.Fade = new Vector3(0.01f, 0.8f, 0f);
        scorch.AgePower = 4f;
        scorch.EaseOut = 8f;
        scorch.Cover = 0.85f;
        FxPiece crack = Piece(Cracks(Random.Range(0, 4)), floor + Vector3.up * 0.05f, turn, hue, seconds, radius * 0.55f, radius);
        crack.Cells = new Vector2(2f, 7f);
        crack.Flow = new Vector2(0f, -1.2f);
        crack.Fade = new Vector3(0.01f, 0.6f, 0.3f);
        crack.AgePower = 2.6f;
        crack.EaseOut = 9f;
    }

    /// <summary>Spikes of broken floor thrown up in a ring, leaning out; they sink back.</summary>
    public static void Spikes(Vector3 floor, float radius, int count, float height, Hue hue)
    {
        float start = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            Vector3 way = Quaternion.Euler(0f, start + 360f * i / count + Random.Range(-14f, 14f), 0f) * Vector3.forward;
            SpikeFx.Raise(floor + way * radius * Random.Range(0.8f, 1.1f), way, height * Random.Range(0.6f, 1.15f), hue, Random.Range(0f, 0.06f));
        }
    }

    /// <summary>A ribbon of fire behind a point on something. It draws while its <c>emitting</c> is true.</summary>
    public static TrailRenderer Trail(Transform parent, Vector3 at, float width, float seconds, Hue hue)
    {
        var go = new GameObject("HellTrail");
        go.transform.SetParent(parent, true);
        go.transform.position = at;
        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Shared("trail", "HellFx", hue, m =>
        {
            m.SetVector("_Cells", new Vector4(9f, 2.4f, 0f, 0f));
            m.SetVector("_Flow", new Vector4(5f, 0f, 0f, 0f));
            m.SetVector("_Fade", new Vector4(0.45f, 0.45f, 0f, 0f));
            m.SetFloat("_UseTime", 1f);
        });
        trail.time = seconds;
        trail.minVertexDistance = 0.12f;
        trail.widthMultiplier = width;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.15f));
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.4f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = fade;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.emitting = false;
        return trail;
    }

    // ---------------- Sprays
    public enum Grain { Ember, Streak, Flame, Smoke, Rock }
    public enum Shape { Cone, Ring, Ball }

    /// <summary>A spray of particles. The defaults are a puff of embers going up.</summary>
    public class Spray
    {
        public Grain Grain = Grain.Ember;
        public Shape Shape = Shape.Cone;
        public int Count = 12;            // at once, or
        public float Rate;                // a second, for as long as it's left playing
        public Vector3 Way = Vector3.up;
        public float Angle = 35f, Radius = 0.2f;
        public Vector2 Speed = new Vector2(2f, 6f), Size = new Vector2(0.05f, 0.12f), Life = new Vector2(0.4f, 0.8f);
        public float Gravity, Drag;
        public bool Unscaled;
        public Transform Parent;          // rides on this (the particles themselves stay in the world)
    }

    public static ParticleSystem Emit(Vector3 at, Hue hue, Spray s)
    {
        var go = new GameObject("HellSpray");
        go.SetActive(false); // so it can be set up before it starts
        go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.forward, s.Way));
        if (s.Parent != null) go.transform.SetParent(s.Parent, true);
        var system = go.AddComponent<ParticleSystem>();

        var main = system.main;
        main.loop = s.Rate > 0f;
        main.duration = 1f;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = new ParticleSystem.MinMaxCurve(s.Speed.x, s.Speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(s.Size.x, s.Size.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(s.Life.x, s.Life.y);
        main.gravityModifier = s.Gravity;
        main.maxParticles = 300;
        main.useUnscaledTime = s.Unscaled;
        main.stopAction = s.Rate > 0f ? ParticleSystemStopAction.None : ParticleSystemStopAction.Destroy;

        var emission = system.emission;
        emission.rateOverTime = s.Rate;
        if (s.Rate <= 0f) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)s.Count) });

        var shape = system.shape;
        shape.shapeType = s.Shape == Shape.Cone ? ParticleSystemShapeType.Cone : s.Shape == Shape.Ring ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
        shape.angle = s.Angle;
        shape.radius = Mathf.Max(0.01f, s.Radius);
        shape.radiusThickness = s.Shape == Shape.Ring ? 0.35f : 1f;

        if (s.Drag > 0f)
        {
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.4f;
            limit.dampen = s.Drag;
        }

        var burn = system.colorOverLifetime; // the alpha burns it away (HellParticle)
        burn.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(s.Grain == Grain.Smoke ? 0.8f : s.Grain == Grain.Rock ? 0.6f : 0.95f, 0.4f), new GradientAlphaKey(0.1f, 1f) });
        burn.color = gradient;

        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, s.Grain == Grain.Smoke ? AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.3f)
            : s.Grain == Grain.Rock ? new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0f))
            : AnimationCurve.EaseInOut(0f, 1f, 1f, s.Grain == Grain.Flame ? 0.6f : 0.3f));

        var view = go.GetComponent<ParticleSystemRenderer>();
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        switch (s.Grain)
        {
            case Grain.Streak:
                view.renderMode = ParticleSystemRenderMode.Stretch;
                view.velocityScale = 0.05f;
                view.lengthScale = 2.5f;
                break;
            case Grain.Ember:
                view.renderMode = ParticleSystemRenderMode.Stretch;
                view.velocityScale = 0.02f;
                view.lengthScale = 1f;
                break;
            case Grain.Rock:
                view.renderMode = ParticleSystemRenderMode.Mesh;
                view.mesh = Chip;
                main.startRotation3D = true;
                main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                var tumble = system.rotationOverLifetime;
                tumble.enabled = true;
                tumble.separateAxes = true;
                tumble.x = tumble.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
                break;
            default:
                view.renderMode = ParticleSystemRenderMode.Billboard;
                var sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 4;
                sheet.numTilesY = s.Grain == Grain.Flame ? 2 : 1;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
                if (s.Grain == Grain.Flame) sheet.cycleCount = 2;
                else sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                if (s.Grain == Grain.Flame) view.flip = new Vector3(0.5f, 0f, 0f);
                break;
        }
        view.sharedMaterial = s.Grain == Grain.Rock
            ? Shared("rock", "HellRock", hue, m => m.SetFloat("_Heat", 0.8f))
            : Shared(s.Grain.ToString(), "HellParticle", hue, m =>
            {
                m.mainTexture = s.Grain == Grain.Flame ? FlameSheet : s.Grain == Grain.Smoke ? SmokeSheet : Texture2D.whiteTexture;
                m.SetFloat("_Cover", s.Grain == Grain.Smoke ? 0.75f : 0.5f);
            });
        go.SetActive(true);
        system.Play();
        return system;
    }

    /// <summary>Stops a spray that plays on, and clears it up once the last of it has gone.</summary>
    public static void End(ParticleSystem system)
    {
        if (system == null) return;
        system.transform.SetParent(null, true);
        system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Object.Destroy(system.gameObject, 3f);
    }

    public static void Embers(Vector3 at, Vector3 way, int count, float speed, Hue hue, float angle = 40f, bool unscaled = false) =>
        Emit(at, hue, new Spray { Count = count, Way = way, Angle = angle, Speed = new Vector2(speed * 0.35f, speed), Gravity = 0.9f, Drag = 0.04f, Unscaled = unscaled });

    public static void Smoke(Vector3 at, float radius, int count, float speed, Hue hue) =>
        Emit(at, hue, new Spray { Grain = Grain.Smoke, Shape = Shape.Ring, Count = count, Way = Vector3.up, Radius = radius, Speed = new Vector2(speed * 0.4f, speed),
            Size = new Vector2(radius * 0.35f + 0.25f, radius * 0.6f + 0.5f), Life = new Vector2(0.5f, 1.1f), Drag = 0.12f, Gravity = -0.06f });

    public static void Rubble(Vector3 at, float radius, int count, float speed, Hue hue) =>
        Emit(at, hue, new Spray { Grain = Grain.Rock, Count = count, Way = Vector3.up, Angle = 38f, Radius = radius, Speed = new Vector2(speed * 0.5f, speed),
            Size = new Vector2(0.08f, 0.3f), Life = new Vector2(0.6f, 1.1f), Gravity = 2.2f });

    // ---------------- The elements (infusion gems, a Swift gauntlet's jabs)
    /// <summary>A small burst of an element where a blow lands.</summary>
    public static void ElementHit(Vector3 at, float size, Color colour, bool unscaled = false)
    {
        Hue hue = Hue.From(colour);
        Splinters(at, size, hue, 0.18f).Unscaled = unscaled;
        Embers(at, Vector3.up, 4 + Mathf.RoundToInt(size * 4f), 3f + size * 1.5f, hue, 75f, unscaled);
    }

    /// <summary>A wave of an element going out over the floor.</summary>
    public static void ElementWave(Vector3 at, float radius, Color colour)
    {
        Hue hue = Hue.From(colour);
        Vector3 floor = EnemyFx.FloorUnder(at);
        GroundRing(floor, radius * 0.15f, radius, hue, 0.5f).Unscaled = true;
        Crown(floor, radius * 0.1f, radius * 0.9f, 0.9f, hue, 0.45f).Unscaled = true;
        Embers(floor, Vector3.up, 18, 5f, hue, 60f, true);
    }

    // ---------------- Meshes, made once
    private static readonly Dictionary<float, Mesh> Rings = new Dictionary<float, Mesh>(), Discs = new Dictionary<float, Mesh>(),
        Bands = new Dictionary<float, Mesh>(), Arcs = new Dictionary<float, Mesh>();
    private static readonly Mesh[] Stars = new Mesh[4], CrackMeshes = new Mesh[4];
    private static Mesh _chip, _spike, _quad, _ticks, _pointer;

    private static Mesh Kept(Dictionary<float, Mesh> shelf, float key, System.Func<Mesh> make)
    {
        if (!shelf.TryGetValue(key, out Mesh mesh) || mesh == null) shelf[key] = mesh = make();
        return mesh;
    }

    /// <summary>A flat ring on the floor, one metre out; u round it, v from its inside edge to its outside.</summary>
    public static Mesh Ring(float inner) => Kept(Rings, inner, () => Strip(48, 360f, (a, v) => Round(a) * Mathf.Lerp(inner, 1f, v)));

    /// <summary>The same, standing up, to be turned to the camera.</summary>
    public static Mesh Disc(float inner) => Kept(Discs, inner, () => Strip(48, 360f, (a, v) =>
    {
        Vector3 r = Round(a) * Mathf.Lerp(inner, 1f, v);
        return new Vector3(r.x, r.z, 0f);
    }));

    /// <summary>A wall round a circle one metre out and one high, opening to <paramref name="flare"/> times as wide at the top.</summary>
    public static Mesh Band(float flare) => Kept(Bands, flare, () => Strip(40, 360f, (a, v) => Round(a) * Mathf.Lerp(1f, flare, v) + Vector3.up * v));

    /// <summary>Part of a wall: this many degrees of it, in front.</summary>
    public static Mesh Arc(float degrees) => Kept(Arcs, degrees, () => Strip(24, degrees, (a, v) => Round(a) + Vector3.up * v));

    /// <summary>A flat blade of a sweep: this many degrees of a ring, in front, coming to points.</summary>
    public static Mesh Crescent(float degrees) => Kept(Arcs, degrees + 1000f, () => Strip(24, degrees, (a, v) =>
    {
        float end = Mathf.Cos(Mathf.Clamp(a / (degrees * 0.5f), -1f, 1f) * Mathf.PI * 0.5f);
        return Round(a) * Mathf.Lerp(1f - 0.42f * end, 1f, v);
    }));

    private static Vector3 Round(float degrees) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), 0f, Mathf.Cos(degrees * Mathf.Deg2Rad));

    private static Mesh Strip(int steps, float degrees, System.Func<float, float, Vector3> at)
    {
        var points = new Vector3[(steps + 1) * 2];
        var uv = new Vector2[points.Length];
        var colours = new Color32[points.Length];
        var triangles = new int[steps * 6];
        for (int i = 0; i <= steps; i++)
        {
            float u = i / (float)steps, a = (u - 0.5f) * degrees;
            for (int v = 0; v < 2; v++)
            {
                points[i * 2 + v] = at(a, v);
                uv[i * 2 + v] = new Vector2(u, v);
                colours[i * 2 + v] = new Color32(255, 255, 255, 255);
            }
            if (i == steps) break;
            int t = i * 6, p = i * 2;
            triangles[t] = p; triangles[t + 1] = p + 1; triangles[t + 2] = p + 2;
            triangles[t + 3] = p + 2; triangles[t + 4] = p + 1; triangles[t + 5] = p + 3;
        }
        return Made(points, uv, colours, triangles);
    }

    private static Mesh Made(Vector3[] points, Vector2[] uv, Color32[] colours, int[] triangles)
    {
        var mesh = new Mesh { name = "HellFx", hideFlags = HideFlags.DontSave, vertices = points, uv = uv, colors32 = colours, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private class Builder
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

        private int Point(Vector3 p, Vector2 uv, float alpha = 1f)
        {
            _points.Add(p);
            _uv.Add(uv);
            _colours.Add(new Color32(255, 255, 255, (byte)(alpha * 255f)));
            return _points.Count - 1;
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            _triangles.Add(Point(a, ua));
            _triangles.Add(Point(b, ub));
            _triangles.Add(Point(c, uc));
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float v0, float v1)
        {
            int i = Point(a, new Vector2(0f, v0));
            Point(b, new Vector2(1f, v0));
            Point(c, new Vector2(1f, v1));
            Point(d, new Vector2(0f, v1));
            _triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        public Mesh Mesh() => Made(_points.ToArray(), _uv.ToArray(), _colours.ToArray(), _triangles.ToArray());
    }

    /// <summary>Long thin splinters out from a point, facing along z; v from the middle to the tips.</summary>
    public static Mesh Star(int kind)
    {
        if (Stars[kind] != null) return Stars[kind];
        var random = new System.Random(40 + kind);
        float Roll(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
        var mesh = new Builder();
        int count = 9 + kind * 2;
        for (int i = 0; i < count; i++)
        {
            float a = (i + Roll(-0.3f, 0.3f)) / count * Mathf.PI * 2f, reach = i % 3 == 0 ? Roll(0.85f, 1f) : Roll(0.4f, 0.7f), half = Roll(0.035f, 0.075f);
            Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a)), side = new Vector3(-way.y, way.x) * half;
            Vector3 belly = way * reach * 0.3f, tip = way * reach;
            mesh.Triangle(Vector3.zero, belly + side, belly - side, new Vector2(0.5f, 0f), new Vector2(0f, 0.2f), new Vector2(1f, 0.2f));
            mesh.Triangle(belly + side, tip, belly - side, new Vector2(0f, 0.2f), new Vector2(0.5f, 1f), new Vector2(1f, 0.2f));
        }
        return Stars[kind] = mesh.Mesh();
    }

    /// <summary>Jagged, forking cracks out from a point over the floor; v along each from the middle.</summary>
    public static Mesh Cracks(int kind)
    {
        if (CrackMeshes[kind] != null) return CrackMeshes[kind];
        var random = new System.Random(90 + kind);
        float Roll(float lo, float hi) => lo + (float)random.NextDouble() * (hi - lo);
        var mesh = new Builder();

        void Run(Vector3 from, float angle, float length, float width, float v0)
        {
            int steps = Mathf.Max(3, Mathf.RoundToInt(length / 0.12f));
            Vector3 at = from;
            for (int i = 0; i < steps; i++)
            {
                angle += Roll(-0.5f, 0.5f);
                Vector3 way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)), next = at + way * (length / steps);
                float w0 = width * (1f - i / (float)steps), w1 = width * (1f - (i + 1) / (float)steps);
                Vector3 side = new Vector3(way.z, 0f, -way.x);
                float a = Mathf.Lerp(v0, 1f, i / (float)steps), b = Mathf.Lerp(v0, 1f, (i + 1) / (float)steps);
                mesh.Quad(at - side * w0, at + side * w0, next + side * w1, next - side * w1, a, b);
                if (i > 0 && i < steps - 1 && Roll(0f, 1f) < 0.3f) Run(next, angle + Roll(0.5f, 1f) * (Roll(0f, 1f) < 0.5f ? 1f : -1f), length * 0.4f, w1 * 0.8f, b);
                at = next;
            }
        }

        int arms = 6 + kind;
        for (int i = 0; i < arms; i++) Run(Vector3.zero, (i + Roll(-0.3f, 0.3f)) / arms * Mathf.PI * 2f, Roll(0.65f, 1f), Roll(0.03f, 0.055f), 0f);
        return CrackMeshes[kind] = mesh.Mesh();
    }

    /// <summary>An upright sheet, one metre along z and one high.</summary>
    public static Mesh Sheet
    {
        get
        {
            if (_quad != null) return _quad;
            var mesh = new Builder();
            mesh.Quad(Vector3.zero, Vector3.forward, Vector3.forward + Vector3.up, Vector3.up, 0f, 1f);
            return _quad = mesh.Mesh();
        }
    }

    /// <summary>A pointer, flat on the floor along z: one metre long, its widest half a metre either side.</summary>
    public static Mesh Pointer
    {
        get
        {
            if (_pointer != null) return _pointer;
            var mesh = new Builder();
            Vector3 l = new Vector3(-0.5f, 0f, 0.15f), r = new Vector3(0.5f, 0f, 0.15f);
            Vector2 flat = new Vector2(0.5f, 0.5f);
            mesh.Triangle(Vector3.zero, l, r, flat, flat, flat);
            mesh.Triangle(l, Vector3.forward, r, flat, flat, flat);
            return _pointer = mesh.Mesh();
        }
    }

    /// <summary>The twelve marks of a clock face, flat on the floor, one metre out.</summary>
    public static Mesh Ticks
    {
        get
        {
            if (_ticks != null) return _ticks;
            var mesh = new Builder();
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Round(i * 30f), side = new Vector3(way.z, 0f, -way.x) * (i % 3 == 0 ? 0.035f : 0.018f);
                float from = i % 3 == 0 ? 0.72f : 0.82f;
                mesh.Quad(way * from - side, way * from + side, way * 0.93f + side, way * 0.93f - side, 0.4f, 0.6f);
            }
            return _ticks = mesh.Mesh();
        }
    }

    /// <summary>A shard of rock, for spikes: one high, its point up; v from its foot to its point.</summary>
    public static Mesh Spike
    {
        get
        {
            if (_spike != null) return _spike;
            var mesh = new Builder();
            var foot = new[] { new Vector3(-0.28f, 0f, -0.2f), new Vector3(0.25f, 0f, -0.26f), new Vector3(0.3f, 0f, 0.2f), new Vector3(-0.22f, 0f, 0.27f) };
            Vector3 tip = new Vector3(0.06f, 1f, 0.04f);
            for (int i = 0; i < 4; i++)
                mesh.Triangle(foot[(i + 1) % 4], foot[i], tip, Vector2.zero, Vector2.zero, Vector2.one);
            return _spike = mesh.Mesh();
        }
    }

    private static Mesh Chip
    {
        get
        {
            if (_chip != null) return _chip;
            var mesh = new Builder();
            Vector3 a = new Vector3(0f, 0.6f, 0f), b = new Vector3(-0.5f, -0.3f, 0.35f), c = new Vector3(0.45f, -0.25f, 0.3f), d = new Vector3(0.05f, -0.2f, -0.55f);
            foreach (Vector3[] f in new[] { new[] { a, c, b }, new[] { a, d, c }, new[] { a, b, d }, new[] { b, c, d } })
                mesh.Triangle(f[0], f[1], f[2], Vector2.zero, Vector2.zero, Vector2.zero);
            return _chip = mesh.Mesh();
        }
    }

    // ---------------- Textures: heat in red, shape in alpha
    private static Texture2D _flames, _smoke;

    // Eight frames of a tongue of flame: heat let in along the bottom, carried up, cooling as it goes.
    private static Texture2D FlameSheet
    {
        get
        {
            if (_flames != null) return _flames;
            const int w = 24, h = 32;
            var random = new System.Random(7);
            var heat = new float[w, h];
            var pixels = new Color32[w * 4 * h * 2];
            for (int step = 0, frame = 0; frame < 8; step++)
            {
                for (int x = 0; x < w; x++)
                {
                    float off = Mathf.Abs(x - (w - 1) * 0.5f) / (w * 0.5f);
                    heat[x, 0] = off < 0.72f ? 1f - off * 0.4f : 0f;
                    for (int y = h - 1; y > 0; y--)
                    {
                        int from = Mathf.Clamp(x + random.Next(-1, 2), 0, w - 1);
                        heat[x, y] = Mathf.Max(0f, heat[from, y - 1] - (float)random.NextDouble() * 0.055f - 0.012f - off * 0.03f);
                    }
                }
                if (step < 50 || step % 3 != 0) continue;
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        float lit = heat[x, y] * Mathf.Clamp01((y + 2) / 6f); // no hard edge at its foot
                        pixels[((1 - frame / 4) * h + y) * w * 4 + frame % 4 * w + x] = new Color32((byte)(lit * 255f), 0, 0, (byte)(lit > 0.06f ? 255 : 0));
                    }
                frame++;
            }
            return _flames = Textured(w * 4, h * 2, pixels);
        }
    }

    // Four puffs: a few round lumps run together.
    private static Texture2D SmokeSheet
    {
        get
        {
            if (_smoke != null) return _smoke;
            const int s = 24;
            var random = new System.Random(3);
            var pixels = new Color32[s * 4 * s];
            for (int frame = 0; frame < 4; frame++)
            {
                var lumps = new Vector3[6];
                for (int i = 0; i < lumps.Length; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f, out_ = 2.5f + (float)random.NextDouble() * 3f;
                    lumps[i] = new Vector3(11.5f + Mathf.Cos(a) * out_, 11.5f + Mathf.Sin(a) * out_, 4.5f + (float)random.NextDouble() * 2.5f);
                }
                for (int x = 0; x < s; x++)
                    for (int y = 0; y < s; y++)
                    {
                        float deep = 1f - Vector2.Distance(new Vector2(x, y), new Vector2(11.5f, 11.5f)) / 6.5f;
                        foreach (Vector3 l in lumps) deep = Mathf.Max(deep, 1f - Vector2.Distance(new Vector2(x, y), l) / l.z);
                        float lit = Mathf.Clamp01(0.25f + deep * 0.6f + (y - 11.5f) / s * 0.5f); // lighter on top
                        pixels[y * s * 4 + frame * s + x] = new Color32((byte)(lit * 255f), 0, 0, (byte)(deep > 0f ? 255 : 0));
                    }
            }
            return _smoke = Textured(s * 4, s, pixels);
        }
    }

    private static Texture2D Textured(int width, int height, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }
}

/// <summary>One burning shape of an effect (<see cref="HellFx.Piece"/>): grows, drifts, turns, burns out, and is gone.</summary>
public class FxPiece : MonoBehaviour
{
    public Hue Hue;
    public float Seconds = 0.4f, Delay;
    public Vector3 From = Vector3.one, To = Vector3.one, Drift;
    public float EaseOut = 3f;               // how hard it bursts out before it slows
    public float AgeFrom, AgePower = 1.6f;   // how much of it stays whole, and for how long
    public Vector2 Cells = new Vector2(24f, 3f), Flow = new Vector2(0f, -2f);
    public Vector3 Fade = new Vector3(0.1f, 0.8f, 0f);
    public float Cover = 0.8f;
    public float Spin;                       // degrees a second, about its own up
    public float Roll;                       // turned to the camera, rolled this far
    public bool FaceCamera, Unscaled;
    public Transform Follow;
    public Vector3 FollowOffset;
    public bool FollowTurn;
    public bool Held;                        // stays till it's told to End

    private static readonly int CoreId = Shader.PropertyToID("_Core"), MidId = Shader.PropertyToID("_Mid"), EdgeId = Shader.PropertyToID("_Edge"),
        AgeId = Shader.PropertyToID("_Age"), CellsId = Shader.PropertyToID("_Cells"), FlowId = Shader.PropertyToID("_Flow"),
        FadeId = Shader.PropertyToID("_Fade"), ClockId = Shader.PropertyToID("_Clock"), SeedId = Shader.PropertyToID("_Seed"), CoverId = Shader.PropertyToID("_Cover");
    private static MaterialPropertyBlock _block;

    private MeshRenderer _view;
    private float _t, _clock, _seed, _turned;
    private float _ending = -1f, _endSeconds;
    private bool _following;

    private void Awake()
    {
        _view = GetComponent<MeshRenderer>();
        _view.enabled = false;
        _seed = Random.Range(0f, 50f);
    }

    /// <summary>Lets go of a piece that's being held: it burns out over this long.</summary>
    public void End(float seconds)
    {
        if (!Held) return;
        Held = false;
        _ending = 0f;
        _endSeconds = Mathf.Max(0.01f, seconds);
    }

    private void LateUpdate()
    {
        float step = Unscaled ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.deltaTime;
        if (Unscaled && Time.timeScale == 0f) step = 0f; // a menu's up
        if (Delay > 0f) { Delay -= step; return; }
        if (Follow != null) _following = true;
        else if (_following) { Destroy(gameObject); return; }

        _t += step;
        _clock += step;
        float u = Mathf.Clamp01(_t / Seconds), age;
        if (_ending >= 0f)
        {
            _ending += step;
            age = Mathf.Lerp(AgeFrom, 1f, _ending / _endSeconds);
            if (_ending >= _endSeconds) { Destroy(gameObject); return; }
        }
        else if (Held) age = AgeFrom;
        else
        {
            if (_t >= Seconds) { Destroy(gameObject); return; }
            age = Mathf.Lerp(AgeFrom, 1f, Mathf.Pow(u, AgePower));
        }

        transform.localScale = Vector3.LerpUnclamped(From, To, 1f - Mathf.Pow(1f - u, EaseOut));
        if (Follow != null)
        {
            transform.position = Follow.position + (FollowTurn ? Follow.rotation * FollowOffset : FollowOffset);
            _turned += Spin * step;
            if (FollowTurn) transform.rotation = Follow.rotation * Quaternion.Euler(0f, _turned, 0f);
            else if (Spin != 0f) transform.Rotate(0f, Spin * step, 0f, Space.Self);
        }
        else
        {
            transform.position += Drift * step;
            if (Spin != 0f) transform.Rotate(0f, Spin * step, 0f, Space.Self);
        }
        if (FaceCamera && Camera.main != null) transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, Roll);

        _block ??= new MaterialPropertyBlock();
        _block.SetColor(CoreId, Hue.Core);
        _block.SetColor(MidId, Hue.Mid);
        _block.SetColor(EdgeId, Hue.Edge);
        _block.SetFloat(AgeId, age);
        _block.SetVector(CellsId, Cells);
        _block.SetVector(FlowId, Flow);
        _block.SetVector(FadeId, Fade);
        _block.SetFloat(ClockId, _clock);
        _block.SetFloat(SeedId, _seed);
        _block.SetFloat(CoverId, Cover);
        _view.SetPropertyBlock(_block);
        _view.enabled = true;
    }
}

/// <summary>A spike of broken floor: shoots up glowing, cools, sinks back.</summary>
public class SpikeFx : MonoBehaviour
{
    private static readonly int HeatId = Shader.PropertyToID("_Heat"), CoreId = Shader.PropertyToID("_Core"), MidId = Shader.PropertyToID("_Mid");
    private static MaterialPropertyBlock _block;
    private static Material _material;

    private MeshRenderer _view;
    private Hue _hue;
    private Vector3 _foot, _along;
    private float _t, _height;

    public static void Raise(Vector3 floor, Vector3 lean, float height, Hue hue, float delay)
    {
        if (_material == null) _material = new Material(HellFx.Load("HellRock"));
        var go = new GameObject("HellSpike", typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = HellFx.Spike;
        var spike = go.AddComponent<SpikeFx>();
        spike._view = go.GetComponent<MeshRenderer>();
        spike._view.sharedMaterial = _material;
        spike._view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        spike._view.enabled = false;
        spike._hue = hue;
        spike._height = height;
        spike._t = -delay;
        spike._along = (Vector3.up + lean * Random.Range(0.5f, 0.9f)).normalized;
        spike._foot = floor - spike._along * 0.1f;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, spike._along) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
    }

    private void Update()
    {
        _t += Time.deltaTime;
        if (_t < 0f) return;
        const float up = 0.09f, stay = 0.55f, down = 0.35f;
        if (_t > up + stay + down) { Destroy(gameObject); return; }
        float out_ = _t < up ? Mathf.Sqrt(_t / up) : _t < up + stay ? 1f : 1f - (_t - up - stay) / down;
        transform.position = _foot - _along * (_height * (1f - out_));
        transform.localScale = new Vector3(_height * 0.55f, _height, _height * 0.55f);
        _block ??= new MaterialPropertyBlock();
        _block.SetColor(CoreId, _hue.Core);
        _block.SetColor(MidId, _hue.Mid);
        _block.SetFloat(HeatId, Mathf.Clamp01(0.9f - _t / 0.5f));
        _view.SetPropertyBlock(_block);
        _view.enabled = true;
    }
}
