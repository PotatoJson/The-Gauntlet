using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything Brutus's fight sets alight, made of <see cref="HellFx"/>: his blows, his charge, his grabs, his roar, the wards
/// round his arena. Fire in phase 1; hellfire, crimson and violet, in phase 2.
/// </summary>
public static class BrutusFx
{
    public static Hue HueOf(bool phase2) => phase2 ? Hue.Hell : Hue.Fire;

    private static void Kick(Vector3 way, float amount)
    {
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(way, amount);
    }

    // ---------------- Blows
    /// <summary>A fist or a blade landing in the air: splinters, a ring, sparks thrown on the way it was going.</summary>
    public static void Blow(Vector3 at, Vector3 way, Hue hue, float size = 1.8f)
    {
        HellFx.Splinters(at, size, hue, 0.2f);
        HellFx.AirRing(at, size * 0.2f, size * 0.8f, hue, 0.26f);
        HellFx.Emit(at, hue, new HellFx.Spray { Grain = HellFx.Grain.Streak, Count = 12, Way = way, Angle = 32f, Speed = new Vector2(7f, 14f), Size = new Vector2(0.05f, 0.1f), Life = new Vector2(0.15f, 0.35f), Drag = 0.12f });
        HellFx.Embers(at, way + Vector3.up * 0.4f, 8, 5f, hue, 55f);
    }

    /// <summary>A blow into the floor: it splits, throws up spikes and rubble, and a crown of fire goes out.</summary>
    public static void Slam(Vector3 at, float radius, Hue hue)
    {
        Vector3 floor = EnemyFx.FloorUnder(at);
        HellFx.Fissure(floor, radius * 1.15f, hue);
        HellFx.Crown(floor, radius * 0.25f, radius * 0.85f, radius * 0.55f, hue, 0.42f);
        HellFx.GroundRing(floor, radius * 0.2f, radius * 1.4f, hue, 0.4f, 0.78f);
        HellFx.GroundRing(floor, radius * 0.4f, radius * 1.7f, Hue.Dust, 0.6f, 0.55f).Delay = 0.04f;
        HellFx.Spikes(floor, radius * 0.5f, 5 + Mathf.RoundToInt(radius), radius * 0.42f, hue);
        HellFx.Rubble(floor, radius * 0.4f, 6 + Mathf.RoundToInt(radius * 2f), 3f + radius * 1.4f, hue);
        HellFx.Embers(floor, Vector3.up, 10 + Mathf.RoundToInt(radius * 3f), 4f + radius * 1.2f, hue, 50f);
        HellFx.Smoke(floor, radius * 0.7f, 5 + Mathf.RoundToInt(radius), 2.5f, Hue.Dust);
    }

    /// <summary>A blade into the floor: the slam, and a wall of fire running on along the cut.</summary>
    public static void Cleave(Vector3 at, Vector3 way, float radius, Hue hue)
    {
        Slam(at, radius * 0.7f, hue);
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f) return;
        Vector3 floor = EnemyFx.FloorUnder(at);
        FxPiece wall = HellFx.Piece(HellFx.Sheet, floor - way.normalized * 0.4f, Quaternion.LookRotation(way), hue, 0.6f,
            new Vector3(1f, 1f, 0.6f), new Vector3(1f, 2.6f, radius * 1.7f));
        wall.Cells = new Vector2(20f, 5f);
        wall.Flow = new Vector2(0f, -4f);
        wall.Fade = new Vector3(0.02f, 0.9f, 0.08f);
        FxPiece cut = HellFx.Piece(HellFx.Ring(0f), floor + way.normalized * radius * 0.6f + Vector3.up * 0.05f, Quaternion.LookRotation(way), hue, 1.1f,
            new Vector3(0.12f, 1f, 0.4f), new Vector3(0.14f, 1f, radius * 0.95f));
        cut.Cells = new Vector2(10f, 2f);
        cut.AgePower = 2.6f;
        cut.Fade = new Vector3(0.01f, 0.7f, 0f);
    }

    /// <summary>The heat of a landed foot, or a post grinding up out of the floor.</summary>
    public static void Step(Vector3 at, float radius, Hue hue)
    {
        Vector3 floor = EnemyFx.FloorUnder(at);
        FxPiece print = HellFx.Piece(HellFx.Ring(0f), floor + Vector3.up * 0.04f, Quaternion.identity, hue, 0.8f, radius * 0.5f, radius * 0.62f);
        print.Cells = new Vector2(9f, 2f);
        print.AgePower = 1.2f;
        print.Fade = new Vector3(0.01f, 0.9f, 0f);
        HellFx.Crown(floor, radius * 0.4f, radius * 0.75f, radius * 0.5f, hue, 0.3f);
        HellFx.Smoke(floor, radius * 0.6f, 4, 2f, Hue.Dust);
        HellFx.Rubble(floor, radius * 0.4f, 4, 4f, hue);
    }

    // ---------------- The charge
    /// <summary>Drawing himself up to charge: fire drawn in to him along the floor, then let out in a breath.</summary>
    public static void Windup(Transform boss, Hue hue, float seconds)
    {
        Vector3 floor = EnemyFx.FloorUnder(boss.position);
        for (int i = 0; i < 3; i++)
        {
            FxPiece ring = HellFx.GroundRing(floor, 5.5f, 1.2f, hue, seconds * 0.32f, 0.82f);
            ring.Delay = i * seconds * 0.28f;
            ring.EaseOut = 1f;
            ring.AgePower = 4f;
            ring.AgeFrom = 0.25f;
            ring.Flow = new Vector2(0f, 4f);
        }
        ParticleSystem steam = HellFx.Emit(boss.position + Vector3.up * 3.6f + boss.forward * 2.2f, Hue.Dust, new HellFx.Spray { Grain = HellFx.Grain.Smoke, Rate = 14f, Way = boss.forward, Angle = 24f, Radius = 0.3f, Speed = new Vector2(1.5f, 3f),
            Size = new Vector2(0.5f, 0.9f), Life = new Vector2(0.5f, 0.9f), Parent = boss });
        Object.Destroy(steam.gameObject, seconds + 1.5f);
        var main = steam.main;
        main.loop = false; // a second of it
        HellFx.Embers(floor, Vector3.up, 16, 6f, hue, 65f);
    }

    /// <summary>The floor where the charge will run. Its _Rise goes from 0 to 1.</summary>
    public static Material Lane(float width, float length, Hue hue)
    {
        Material lane = HellFx.NewMaterial("HellLane", hue);
        lane.SetVector("_Size", new Vector4(width, length, 0f, 0f));
        lane.SetFloat("_Rise", 0f);
        return lane;
    }

    /// <summary>What burns round him while he runs: a bow wave ahead, fire and dust behind. Ended with <see cref="Wake.End"/>.</summary>
    public class Wake
    {
        private readonly ParticleSystem _flames, _dust, _sparks;
        private readonly FxPiece _bow, _bow2;

        public Wake(Transform boss, Hue hue)
        {
            _flames = HellFx.Emit(boss.position + Vector3.up * 0.2f, hue, new HellFx.Spray { Grain = HellFx.Grain.Flame, Shape = HellFx.Shape.Ring, Rate = 46f, Way = Vector3.up, Radius = 1.1f, Speed = new Vector2(0.1f, 0.6f),
                Size = new Vector2(0.9f, 1.7f), Life = new Vector2(0.35f, 0.7f), Gravity = -0.25f, Parent = boss });
            _dust = HellFx.Emit(boss.position + Vector3.up * 0.2f, Hue.Dust, new HellFx.Spray { Grain = HellFx.Grain.Smoke, Shape = HellFx.Shape.Ring, Rate = 26f, Way = Vector3.up, Radius = 1.3f, Speed = new Vector2(0.4f, 1.6f),
                Size = new Vector2(0.9f, 1.6f), Life = new Vector2(0.5f, 1f), Drag = 0.1f, Parent = boss });
            _sparks = HellFx.Emit(boss.position + Vector3.up * 2.6f, hue, new HellFx.Spray { Grain = HellFx.Grain.Streak, Shape = HellFx.Shape.Ball, Rate = 40f, Radius = 1.8f, Speed = new Vector2(0.2f, 1f),
                Size = new Vector2(0.05f, 0.1f), Life = new Vector2(0.2f, 0.45f), Parent = boss });
            _bow = Bow(boss, hue, 2.1f, 2.6f, 0.9f);
            _bow2 = Bow(boss, hue, 2.7f, 1.3f, 0.55f);
        }

        private static FxPiece Bow(Transform boss, Hue hue, float radius, float height, float ahead)
        {
            FxPiece bow = HellFx.Piece(HellFx.Arc(150f), boss.position, boss.rotation, hue, 0.2f, new Vector3(radius * 0.4f, height * 0.4f, radius * 0.4f), new Vector3(radius, height, radius));
            bow.Follow = boss;
            bow.FollowTurn = true;
            bow.FollowOffset = new Vector3(0f, 0.05f, ahead);
            bow.Held = true;
            bow.AgeFrom = 0.22f;
            bow.Cells = new Vector2(11f, 2.5f);
            bow.Flow = new Vector2(0f, -7f);
            bow.Fade = new Vector3(0.02f, 0.95f, 0.22f);
            return bow;
        }

        public void End()
        {
            HellFx.End(_flames);
            HellFx.End(_dust);
            HellFx.End(_sparks);
            if (_bow != null) _bow.End(0.22f);
            if (_bow2 != null) _bow2.End(0.16f);
        }
    }

    /// <summary>Stopped dead: what he was pushing ahead of him goes on without him.</summary>
    public static void Skid(Vector3 at, Vector3 along, Hue hue)
    {
        Vector3 floor = EnemyFx.FloorUnder(at);
        FxPiece gust = HellFx.Piece(HellFx.Crescent(120f), floor + Vector3.up * 0.3f, Quaternion.LookRotation(along), hue, 0.4f, 1.6f, 4.6f);
        gust.Drift = along * 3f;
        gust.Cells = new Vector2(14f, 2f);
        gust.Flow = new Vector2(0f, -4f);
        HellFx.GroundRing(floor, 0.8f, 3.2f, Hue.Dust, 0.5f, 0.6f);
        HellFx.Smoke(floor + along, 1.4f, 9, 4f, Hue.Dust);
        HellFx.Rubble(floor + along * 0.5f, 0.8f, 9, 6f, hue);
        HellFx.Embers(floor, along + Vector3.up * 0.7f, 18, 8f, hue, 35f);
    }

    /// <summary>Into a ward with nobody in his arms.</summary>
    public static void Crash(Vector3 at, Vector3 along, Vector3 head, Hue hue)
    {
        Slam(at, 3f, hue);
        HellFx.AirRing(at + Vector3.up * 2.2f, 0.5f, 3.4f, hue, 0.4f, -along);
        HellFx.AirRing(at + Vector3.up * 2.2f, 0.3f, 2.2f, Hue.Gold, 0.3f, -along).Delay = 0.06f;
        HellFx.Splinters(head, 2.6f, Hue.Gold, 0.3f);
    }

    /// <summary>Reeling: burning stars on ribbons round his head.</summary>
    public static void Daze(Transform head, float seconds, float size)
    {
        if (head != null) new GameObject("Daze").AddComponent<DazeFx>().Begin(head, seconds, size);
    }

    // ---------------- Grabs
    /// <summary>A hand closing on them: everything round it drawn in.</summary>
    public static void Snatch(Vector3 at, Hue hue)
    {
        FxPiece star = HellFx.Splinters(at, 2.6f, hue, 0.22f);
        star.From = Vector3.one * 2.8f;
        star.To = Vector3.one * 0.4f;
        star.EaseOut = 2f;
        for (int i = 0; i < 2; i++)
        {
            FxPiece ring = HellFx.AirRing(at, 1.7f + i * 0.8f, 0.35f, hue, 0.22f);
            ring.Delay = i * 0.06f;
            ring.AgePower = 4f;
        }
        HellFx.Embers(at, Vector3.up, 14, 6f, hue, 90f);
        Kick(Vector3.up, 0.06f);
    }

    /// <summary>The wind of a spin, round and round him. Held until the piece is told to End.</summary>
    public static List<FxPiece> Whirl(Transform boss, Hue hue)
    {
        var pieces = new List<FxPiece>();
        for (int i = 0; i < 4; i++)
        {
            bool low = i % 2 == 0;
            float out_ = low ? 2.6f : 3.7f, tall = low ? 0.8f : 1.5f;
            FxPiece blade = HellFx.Piece(HellFx.Arc(140f), boss.position, boss.rotation * Quaternion.Euler(0f, i * 90f, 0f), low ? Hue.Dust : hue, 0.16f,
                new Vector3(1.8f, tall * 0.4f, 1.8f), new Vector3(out_, tall, out_));
            blade.Follow = boss;
            blade.FollowOffset = Vector3.up * (low ? 0.1f : 1.9f);
            blade.Spin = 1150f;
            blade.Held = true;
            blade.AgeFrom = low ? 0.25f : 0.2f;
            blade.Cells = new Vector2(18f, 4f);
            blade.Flow = new Vector2(6f, 0f);
            blade.Fade = new Vector3(0.4f, 0.4f, 0.35f);
            pieces.Add(blade);
        }
        return pieces;
    }

    /// <summary>The instant before he lets go: it all gathers where they are.</summary>
    public static void Gather(Vector3 at, Hue hue)
    {
        FxPiece star = HellFx.Splinters(at, 3.4f, Hue.Gold, 0.3f);
        star.Unscaled = true;
        star.AgePower = 4f;
        FxPiece ring = HellFx.AirRing(at, 3.4f, 0.6f, hue, 0.2f);
        ring.Unscaled = true;
        ring.AgePower = 4f;
    }

    /// <summary>Let go: rings left hanging along the way they went.</summary>
    public static void Hurl(Vector3 at, Vector3 along, Hue hue)
    {
        for (int i = 0; i < 3; i++)
        {
            FxPiece ring = HellFx.AirRing(at + along * (0.8f + i * 1.7f), 0.5f, 2.3f - i * 0.45f, i == 0 ? Hue.Gold : hue, 0.42f, along, 0.74f);
            ring.Delay = i * 0.035f;
            ring.Drift = along * 2f;
        }
        HellFx.Emit(at, hue, new HellFx.Spray { Grain = HellFx.Grain.Streak, Count = 22, Way = along, Angle = 12f, Radius = 0.8f, Speed = new Vector2(14f, 26f), Size = new Vector2(0.06f, 0.12f), Life = new Vector2(0.2f, 0.4f), Drag = 0.06f });
        Vector3 floor = EnemyFx.FloorUnder(at - along * 2f);
        HellFx.GroundRing(floor, 0.8f, 3.6f, Hue.Dust, 0.5f, 0.6f);
        HellFx.Smoke(floor, 1.4f, 7, 3.5f, Hue.Dust);
    }

    /// <summary>A body against a ward, or on the spikes.</summary>
    public static void Splash(Vector3 at, Vector3 out_, Hue hue)
    {
        HellFx.AirRing(at, 0.4f, 3f, hue, 0.4f, out_, 0.72f);
        HellFx.Splinters(at, 2.8f, hue, 0.24f);
        HellFx.Emit(at, hue, new HellFx.Spray { Grain = HellFx.Grain.Streak, Count = 18, Way = out_, Angle = 65f, Speed = new Vector2(6f, 14f), Size = new Vector2(0.06f, 0.12f), Life = new Vector2(0.2f, 0.5f), Drag = 0.1f });
        HellFx.Embers(at, out_ + Vector3.up * 0.5f, 18, 8f, hue, 60f);
    }

    /// <summary>The sword going in.</summary>
    public static void Skewer(Vector3 at, Vector3 way, Hue hue)
    {
        Blow(at, way, hue, 2.2f);
        for (int i = 0; i < 2; i++)
        {
            FxPiece ring = HellFx.AirRing(at + way * (0.5f + i * 0.9f), 0.2f, 1.3f - i * 0.4f, hue, 0.32f, way, 0.7f);
            ring.Delay = i * 0.04f;
        }
        HellFx.Emit(at, hue, new HellFx.Spray { Count = 22, Way = Vector3.up, Angle = 60f, Speed = new Vector2(1f, 5f), Size = new Vector2(0.07f, 0.16f), Life = new Vector2(0.5f, 1f), Gravity = 1.8f });
    }

    // ---------------- The roar into phase 2
    /// <summary>One ring of the roar, going out over the floor.</summary>
    public static void RoarRing(Vector3 feet, float radius, Vector3 mouth, Vector3 way)
    {
        Vector3 floor = EnemyFx.FloorUnder(feet);
        HellFx.GroundRing(floor, radius * 0.25f, radius, Hue.Rage, 0.55f, 0.86f);
        HellFx.Crown(floor, radius * 0.25f, radius * 0.95f, 1.1f + radius * 0.07f, Hue.Rage, 0.5f, 1.08f);
        FxPiece voice = HellFx.AirRing(mouth + way * 0.6f, 0.4f, 3.2f, Hue.Rage, 0.5f, way + Vector3.up * 0.1f, 0.84f);
        voice.Drift = way * 9f;
        HellFx.Embers(floor, Vector3.up, 16, 7f, Hue.Rage, 70f);
    }

    /// <summary>The floor bursting under him: a column of fire, geysers round it, the ground split.</summary>
    public static void Eruption(Vector3 feet, float radius)
    {
        Vector3 floor = EnemyFx.FloorUnder(feet);
        HellFx.Fissure(floor, radius, Hue.Rage, 3f);
        HellFx.Spikes(floor, radius * 0.42f, 12, 1.9f, Hue.Rage);
        FxPiece column = HellFx.Crown(floor, 1.2f, 2.6f, 9f, Hue.Rage, 0.9f, 0.45f);
        column.Cells = new Vector2(9f, 3f);
        column.Flow = new Vector2(0f, -6f);
        for (int i = 0; i < 8; i++)
        {
            Vector3 at = EnemyFx.FloorUnder(floor + Quaternion.Euler(0f, i * 45f + 15f, 0f) * Vector3.forward * radius * 0.62f + Vector3.up);
            FxPiece geyser = HellFx.Crown(at, 0.35f, 0.8f, Random.Range(3.4f, 5f), i % 2 == 0 ? Hue.Rage : Hue.Hell, 0.6f, 0.4f);
            geyser.Cells = new Vector2(6f, 2.5f);
            geyser.Flow = new Vector2(0f, -6f);
            geyser.Delay = 0.08f + i * 0.035f;
        }
        HellFx.Rubble(floor, 1.6f, 22, 10f, Hue.Rage);
        HellFx.Embers(floor, Vector3.up, 60, 13f, Hue.Rage, 45f);
        HellFx.Smoke(floor, 3.2f, 14, 4f, Hue.Soot);
    }

    /// <summary>What he burns with for the rest of it. <see cref="End"/> puts it out.</summary>
    public class Fury
    {
        private readonly ParticleSystem _flames, _smoke, _embers;
        private readonly List<FxPiece> _pieces = new List<FxPiece>();

        public Fury(Transform boss, Animator body)
        {
            Transform chest = body != null ? body.GetBoneTransform(HumanBodyBones.Chest) : null;
            Transform on = chest != null ? chest : boss;
            Vector3 back = chest != null ? chest.position - boss.forward * 0.5f + Vector3.up * 0.6f : boss.position + Vector3.up * 4f;
            _flames = HellFx.Emit(back, Hue.Hell, new HellFx.Spray { Grain = HellFx.Grain.Flame, Shape = HellFx.Shape.Ball, Rate = 34f, Radius = 0.85f, Speed = new Vector2(0.1f, 0.4f),
                Size = new Vector2(0.6f, 1.25f), Life = new Vector2(0.3f, 0.6f), Gravity = -0.55f, Parent = on });
            _smoke = HellFx.Emit(back + Vector3.up * 0.8f, Hue.Soot, new HellFx.Spray { Grain = HellFx.Grain.Smoke, Shape = HellFx.Shape.Ball, Rate = 9f, Radius = 0.7f, Speed = new Vector2(0.2f, 0.6f),
                Size = new Vector2(0.6f, 1.2f), Life = new Vector2(0.7f, 1.3f), Gravity = -0.3f, Parent = on });
            _embers = HellFx.Emit(boss.position + Vector3.up * 0.2f, Hue.Hell, new HellFx.Spray { Shape = HellFx.Shape.Ring, Rate = 22f, Way = Vector3.up, Radius = 1.8f, Speed = new Vector2(0.1f, 0.5f),
                Size = new Vector2(0.06f, 0.14f), Life = new Vector2(0.9f, 1.8f), Gravity = -0.35f, Parent = boss });

            for (int i = 0; i < 2; i++)
            {
                FxPiece ring = HellFx.Piece(HellFx.Ring(i == 0 ? 0.72f : 0.55f), boss.position, Quaternion.identity, i == 0 ? Hue.Hell : Hue.Soot, 0.6f, 0.4f, i == 0 ? 2.3f : 2.7f);
                ring.Follow = boss;
                ring.FollowOffset = Vector3.up * (0.07f - i * 0.02f);
                ring.Spin = i == 0 ? 40f : -15f;
                ring.Held = true;
                ring.AgeFrom = i == 0 ? 0.3f : 0.2f;
                ring.Cells = new Vector2(16f, 2f);
                ring.Flow = new Vector2(0f, -1.6f);
                ring.Fade = new Vector3(0.5f, 0.5f, 0f);
                _pieces.Add(ring);
            }
        }

        public void End()
        {
            HellFx.End(_flames);
            HellFx.End(_smoke);
            HellFx.End(_embers);
            foreach (FxPiece piece in _pieces) if (piece != null) piece.End(0.8f);
        }
    }

    // ---------------- The wards
    public static Material Ward(float width, float height)
    {
        Material ward = HellFx.NewMaterial("HellWard", Hue.Fire);
        ward.SetVector("_Size", new Vector4(width, height, 0f, 0f));
        ward.SetFloat("_Rise", 0f);
        return ward;
    }

    public static void WardStruck(Vector3 at, Vector3 inwards)
    {
        HellFx.AirRing(at, 0.3f, 2.4f, Hue.Fire, 0.36f, inwards, 0.78f);
        HellFx.Splinters(at, 2.2f, Hue.Gold, 0.22f);
        HellFx.Embers(at, inwards, 20, 8f, Hue.Fire, 60f);
    }

    /// <summary>A pane going to pieces: burning shards thrown in over the floor, and its fire falling out of the air.</summary>
    public static void WardBreak(Transform pane, float width, float height, bool loud)
    {
        Vector3 middle = pane.position + Vector3.up * height * 0.5f;
        int parts = loud ? 3 : 2;
        for (int i = 0; i < parts; i++)
        {
            Vector3 at = middle + pane.right * width * ((i + 0.5f) / parts - 0.5f);
            HellFx.Emit(at, Hue.Fire, new HellFx.Spray { Grain = HellFx.Grain.Rock, Shape = HellFx.Shape.Cone, Count = loud ? 12 : 7, Way = pane.forward + Vector3.up * 0.25f, Angle = 40f, Radius = height * 0.35f,
                Speed = new Vector2(2f, 8f), Size = new Vector2(0.12f, 0.42f), Life = new Vector2(0.8f, 1.5f), Gravity = 1.5f });
            HellFx.Emit(at, Hue.Fire, new HellFx.Spray { Grain = HellFx.Grain.Flame, Shape = HellFx.Shape.Ball, Count = loud ? 7 : 4, Radius = height * 0.4f, Speed = new Vector2(0.2f, 1.4f),
                Size = new Vector2(0.7f, 1.4f), Life = new Vector2(0.3f, 0.6f), Gravity = 0.3f });
        }
        HellFx.Embers(middle, pane.forward, loud ? 24 : 10, 7f, Hue.Fire, 70f);
        FxPiece flash = HellFx.Piece(HellFx.Sheet, pane.position - pane.right * width * 0.5f, Quaternion.LookRotation(pane.right, Vector3.up), Hue.Gold, 0.3f,
            new Vector3(1f, height, width), new Vector3(1f, height * 1.15f, width));
        flash.Cells = new Vector2(16f, 9f);
        flash.Fade = new Vector3(0.05f, 0.1f, 0.05f);
        flash.AgeFrom = 0.55f;
    }

    // ---------------- His entrance
    public static void Kindle(Vector3 at)
    {
        HellFx.Emit(at, Hue.Fire, new HellFx.Spray { Grain = HellFx.Grain.Flame, Shape = HellFx.Shape.Ball, Count = 6, Radius = 0.15f, Speed = new Vector2(0.1f, 0.5f), Size = new Vector2(0.4f, 0.8f), Life = new Vector2(0.25f, 0.5f), Gravity = -0.4f });
        HellFx.Splinters(at, 0.9f, Hue.Fire, 0.18f);
        HellFx.Embers(at, Vector3.up, 10, 3f, Hue.Fire, 70f);
    }

    public static void Landing(Vector3 at, float radius)
    {
        Vector3 floor = EnemyFx.FloorUnder(at);
        HellFx.GroundRing(floor, radius * 0.4f, radius * 1.7f, Hue.Dust, 0.55f, 0.55f);
        HellFx.Smoke(floor, radius * 0.6f, 8, 2.6f, Hue.Dust);
        HellFx.Rubble(floor, radius * 0.4f, 7, 3.5f, Hue.Dust);
    }
}

/// <summary>Burning stars on ribbons, round the head of whoever's reeling.</summary>
public class DazeFx : MonoBehaviour
{
    private const int Count = 3;
    private Transform _head;
    private float _until, _size;
    private readonly List<Transform> _stars = new List<Transform>();
    private readonly List<FxPiece> _pieces = new List<FxPiece>();

    public void Begin(Transform head, float seconds, float size)
    {
        _head = head;
        _until = Time.time + seconds;
        _size = size;
        for (int i = 0; i < Count; i++)
        {
            Transform star = new GameObject("Star").transform;
            star.SetParent(transform, false);
            star.position = head.position;
            TrailRenderer ribbon = HellFx.Trail(star, star.position, 0.12f * size, 0.45f, Hue.Gold);
            ribbon.emitting = true;
            FxPiece piece = HellFx.Splinters(star.position, 0.42f * size, Hue.Gold, 0.2f);
            piece.Follow = star;
            piece.Held = true;
            piece.AgeFrom = 0.02f;
            _pieces.Add(piece);
            _stars.Add(star);
        }
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (_head == null || Time.time >= _until)
        {
            foreach (FxPiece piece in _pieces) if (piece != null) Destroy(piece.gameObject);
            Destroy(gameObject);
            return;
        }
        Vector3 over = _head.position + Vector3.up * 0.75f * _size;
        for (int i = 0; i < Count; i++)
        {
            float a = Time.time * 5.2f + i * Mathf.PI * 2f / Count;
            _stars[i].position = over + new Vector3(Mathf.Cos(a), Mathf.Sin(a * 2f + i) * 0.22f, Mathf.Sin(a)) * 0.75f * _size;
            if (_pieces[i] != null) _pieces[i].Roll += 260f * Time.deltaTime;
        }
    }
}
