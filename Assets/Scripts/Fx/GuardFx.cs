using UnityEngine;

/// <summary>
/// The Guard gauntlet's effects, made of <see cref="HellFx"/>: a shield of gold cells while the arms are up, that rings where
/// it's hit and goes to pieces when the stamina behind it does; and a parry, which stops a clock. All of it runs on real
/// time, so it plays on at full speed while a parry has the world slowed.
/// </summary>
public class GuardFx : MonoBehaviour
{
    private const float Radius = 0.95f, Height = 1.45f, Degrees = 105f, Foot = -0.2f; // round the player's middle

    private static readonly int StruckId = Shader.PropertyToID("_Struck"), WaveId = Shader.PropertyToID("_Wave"), ShowId = Shader.PropertyToID("_Show"),
        LowId = Shader.PropertyToID("_Low"), ClockId = Shader.PropertyToID("_Clock");

    private Transform _player;
    private MeshRenderer _view;
    private Material _material;
    private float _show, _wave = 1f, _clock;
    private bool _up;

    public static GuardFx For(Transform player)
    {
        var go = new GameObject("GuardShield", typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = HellFx.Arc(Degrees);
        var fx = go.AddComponent<GuardFx>();
        fx._player = player;
        fx._view = go.GetComponent<MeshRenderer>();
        fx._material = HellFx.NewMaterial("HellShield", Hue.Gold);
        fx._view.sharedMaterial = fx._material;
        fx._view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fx._view.enabled = false;
        return fx;
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }

    private void LateUpdate()
    {
        if (_player == null) { Destroy(gameObject); return; }
        float step = Time.timeScale == 0f ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        _show = Mathf.MoveTowards(_show, _up ? 1f : 0f, step / (_up ? 0.1f : 0.14f));
        _wave = Mathf.Min(1f, _wave + step / 0.4f);
        _clock += step;
        _view.enabled = _show > 0.01f;
        if (!_view.enabled) return;
        transform.SetPositionAndRotation(_player.position + Vector3.up * Foot, _player.rotation);
        transform.localScale = new Vector3(Radius, Height, Radius) * Mathf.Lerp(0.85f, 1f, _show);
        _material.SetFloat(ShowId, _show);
        _material.SetFloat(WaveId, _wave);
        _material.SetFloat(ClockId, _clock);
    }

    private Vector3 Front => _player.position + Vector3.up * 0.5f + _player.forward * Radius;

    /// <summary>The arms go up.</summary>
    public void Raise()
    {
        _up = true;
        _show = 0f;
        _wave = 0f;
        _material.SetVector(StruckId, new Vector4(0.5f, 0.5f, 0f, 0f));
        FxPiece sweep = HellFx.AirRing(Front, 0.2f, 0.85f, Hue.Gold, 0.2f, _player.forward, 0.82f);
        sweep.Unscaled = true;
    }

    public void Lower() => _up = false;

    /// <summary>How much is left behind it, 0 to 1.</summary>
    public void Strength(float left) => _material.SetFloat(LowId, Mathf.Clamp01(1f - left * 2.5f));

    /// <summary>A hit taken on it.</summary>
    public void Block(Vector3 from)
    {
        Vector3 local = Quaternion.Inverse(_player.rotation) * (from - _player.position);
        float side = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(0.01f, local.z)) * Mathf.Rad2Deg / Degrees, -0.35f, 0.35f);
        _material.SetVector(StruckId, new Vector4(0.5f + side, Random.Range(0.45f, 0.65f), 0f, 0f));
        _wave = 0f;
        _show = 1f;

        Vector3 way = _player.rotation * Quaternion.Euler(0f, side * Degrees, 0f) * Vector3.forward;
        Vector3 at = _player.position + Vector3.up * 0.5f + way * (Radius + 0.05f);
        HellFx.Splinters(at, 0.95f, Hue.Gold, 0.16f).Unscaled = true;
        HellFx.AirRing(at, 0.1f, 0.7f, Hue.Gold, 0.22f, way, 0.75f).Unscaled = true;
        HellFx.Emit(at, Hue.Gold, new HellFx.Spray { Grain = HellFx.Grain.Streak, Count = 14, Way = way + Vector3.up * 0.35f, Angle = 55f, Speed = new Vector2(4f, 9f), Size = new Vector2(0.03f, 0.06f),
            Life = new Vector2(0.15f, 0.35f), Gravity = 1.2f, Drag = 0.06f, Unscaled = true });
        // Pushed back on his heels.
        Vector3 floor = EnemyFx.FloorUnder(_player.position);
        HellFx.Smoke(floor - way * 0.3f, 0.4f, 4, 1.4f, Hue.Dust);
    }

    /// <summary>Nothing left behind it: the shield goes to pieces.</summary>
    public void Break()
    {
        _up = false;
        _show = 0f;
        Vector3 at = Front;
        HellFx.Emit(at, Hue.Gold, new HellFx.Spray { Grain = HellFx.Grain.Rock, Count = 22, Way = _player.forward + Vector3.up * 0.5f, Angle = 60f, Radius = 0.5f, Speed = new Vector2(1.5f, 5f), Size = new Vector2(0.06f, 0.18f),
            Life = new Vector2(0.5f, 0.9f), Gravity = 1.8f, Unscaled = true });
        HellFx.AirRing(at, 0.4f, 1.5f, Hue.Rage, 0.3f, _player.forward, 0.8f).Unscaled = true;
        HellFx.Splinters(at, 1.3f, Hue.Rage, 0.22f).Unscaled = true;
        HellFx.Embers(at, Vector3.up, 12, 4f, Hue.Gold, 80f, true);
    }

    /// <summary>A hit turned aside, and the world stopped for this long: the blow bursting on the arms, a wave going out over
    /// the floor, and a clock on it that runs the second out and burns away as time comes back.</summary>
    public void Parry(Vector3 hands, Vector3 from, float seconds)
    {
        _up = false;
        _show = 0f;
        Vector3 way = from - _player.position;
        way.y = 0f;
        way = way.sqrMagnitude > 0.01f ? way.normalized : _player.forward;
        Vector3 floor = EnemyFx.FloorUnder(_player.position);

        // The blow.
        HellFx.Splinters(hands, 2.6f, Hue.Gold, 0.3f).Unscaled = true;
        FxPiece white = HellFx.Splinters(hands, 1.3f, new Hue(Color.white, Color.white, Hue.Gold.Mid), 0.18f);
        white.Unscaled = true;
        for (int i = 0; i < 2; i++)
        {
            FxPiece ring = HellFx.AirRing(hands + way * 0.2f * i, 0.2f, 1.6f + i * 0.9f, Hue.Gold, 0.35f + i * 0.1f, way, 0.86f);
            ring.Delay = i * 0.05f;
            ring.Unscaled = true;
        }
        // Two cuts crossing, where the arms swept it aside.
        for (int i = 0; i < 2; i++)
        {
            FxPiece cut = HellFx.Piece(HellFx.Crescent(130f), hands - way * 0.8f, Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, i == 0 ? 48f : -48f), Hue.Gold, 0.26f, 0.9f, 1.75f);
            cut.Cells = new Vector2(10f, 2f);
            cut.Flow = new Vector2(5f, 0f);
            cut.Fade = new Vector3(0.3f, 0.3f, 0.2f);
            cut.Unscaled = true;
        }
        HellFx.Emit(hands, Hue.Gold, new HellFx.Spray { Grain = HellFx.Grain.Streak, Count = 26, Way = way, Angle = 50f, Speed = new Vector2(7f, 16f), Size = new Vector2(0.04f, 0.08f), Life = new Vector2(0.2f, 0.45f), Drag = 0.1f, Unscaled = true });
        // Splinters of it left hanging in the stopped air.
        HellFx.Emit(hands, Hue.Gold, new HellFx.Spray { Grain = HellFx.Grain.Rock, Shape = HellFx.Shape.Ball, Count = 16, Radius = 0.4f, Speed = new Vector2(2f, 5f), Size = new Vector2(0.04f, 0.12f),
            Life = new Vector2(seconds * 0.8f, seconds * 1.2f), Drag = 0.2f, Unscaled = true });

        // The wave that stops the world.
        for (int i = 0; i < 2; i++)
        {
            FxPiece wave = HellFx.GroundRing(floor, 0.6f, 9f - i * 2.5f, Hue.Gold, 0.6f, 0.93f - i * 0.05f);
            wave.Delay = i * 0.07f;
            wave.Unscaled = true;
        }

        // The clock.
        Held(HellFx.Piece(HellFx.Ring(0.95f), floor + Vector3.up * 0.06f, Quaternion.identity, Hue.Gold, seconds + 0.25f, 0.8f, 2.4f), 8f, new Vector2(30f, 1f), 0f);
        Held(HellFx.Piece(HellFx.Ticks, floor + Vector3.up * 0.06f, _player.rotation, Hue.Gold, seconds + 0.25f, 0.8f, 2.4f), 8f, new Vector2(2f, 1f), -20f);
        Hand(floor, 2.05f, 0.16f, seconds + 0.25f, 360f);
        Hand(floor, 1.35f, 0.24f, seconds + 0.25f, 30f);
    }

    private static void Held(FxPiece piece, float burst, Vector2 cells, float spin)
    {
        piece.Unscaled = true;
        piece.EaseOut = burst;
        piece.AgeFrom = 0.02f;
        piece.AgePower = 7f; // whole till the last of it
        piece.Cells = cells;
        piece.Flow = new Vector2(0.3f, 0f);
        piece.Fade = new Vector3(0.2f, 0.2f, 0f);
        piece.Spin = spin;
    }

    private void Hand(Vector3 floor, float length, float width, float seconds, float turn)
    {
        FxPiece hand = HellFx.Piece(HellFx.Pointer, floor + Vector3.up * 0.07f, _player.rotation, Hue.Gold, seconds, new Vector3(width, 1f, length * 0.3f), new Vector3(width, 1f, length));
        Held(hand, 8f, new Vector2(1f, 1f), turn / seconds);
    }
}
