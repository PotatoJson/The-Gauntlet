using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// The player's own clock. Normally the game's; while a parry has slowed the world (<see cref="WorldSlow"/>) it keeps
/// running at full speed. Anything the player does (moving, swinging, stamina, his arrows) is timed by this one.
/// </summary>
public static class PlayerClock
{
    internal static float Ahead; // how far the player's time has run past the world's

    public static float deltaTime => WorldSlow.Active && Time.timeScale > 0f
        ? Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) : Time.deltaTime;

    public static float time => Time.time + Ahead;
}

/// <summary>
/// Time all but stops for the enemies and everything else, and not for the player: the world's clock is slowed and the
/// player's own (<see cref="PlayerClock"/>, and his Animator's) isn't. Counted in real seconds; a menu's pause holds the
/// count, a cutscene, a death or a new level ends it.
/// </summary>
[DefaultExecutionOrder(-1000)] // the clock is right before anything else this frame reads it
public class WorldSlow : MonoBehaviour
{
    private const float Scale = 0.05f;
    private const float EaseBack = 0.25f;

    private static WorldSlow _instance;

    private float _left;       // real seconds still to go, easing back included
    private float _fixedStep;  // the physics step at normal speed
    private Animator _player;
    private PlayerHealth _health;
    private Volume _volume;
    private VolumeProfile _profile;

    /// <summary>True until the world is back at full speed.</summary>
    public static bool Active => _instance != null && _instance._left > 0f;

    public static void Begin(float seconds, PlayerHealth player)
    {
        if (_instance == null)
        {
            _instance = new GameObject("[WorldSlow]").AddComponent<WorldSlow>();
            DontDestroyOnLoad(_instance.gameObject);
        }
        _instance.StartSlow(seconds, player);
    }

    private void Awake()
    {
        _fixedStep = Time.fixedDeltaTime;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // The colour drains out of the stopped world.
        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _profile.hideFlags = HideFlags.HideAndDontSave;
        ColorAdjustments colour = _profile.Add<ColorAdjustments>();
        colour.saturation.Override(-70f);
        colour.postExposure.Override(0.35f);
        colour.colorFilter.Override(new Color(0.94f, 0.92f, 1f));
        _volume = gameObject.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 90f; // under the low-health vignette
        _volume.weight = 0f;
        _volume.profile = _profile;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Stop();
        if (_profile != null) Destroy(_profile);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Stop();

    private void StartSlow(float seconds, PlayerHealth player)
    {
        _health = player;
        _player = player.GetComponentInChildren<Animator>();
        _left = seconds + EaseBack;
        SetScale(Scale);
    }

    private void Update()
    {
        if (_left > 0f) Tick();
        _volume.weight = Mathf.MoveTowards(_volume.weight, _left > EaseBack ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
    }

    private void Tick()
    {
        // Frozen solid in a menu: the player too.
        if (Time.timeScale == 0f) { SetPlayer(AnimatorUpdateMode.Normal); return; }

        GameplayInputGate gate = GameplayInputGate.Instance;
        if (_health == null || _health.IsDead || (gate != null && gate.IsSuspended)) { Stop(); return; }

        PlayerClock.Ahead += Mathf.Max(0f, PlayerClock.deltaTime - Time.deltaTime);
        _left -= Time.unscaledDeltaTime;
        if (_left <= 0f) { Stop(); return; }

        // Every frame: a hit-stop or a menu closing puts it back to 1.
        SetScale(_left >= EaseBack ? Scale : Mathf.Lerp(1f, Scale, _left / EaseBack));
    }

    private void SetScale(float scale)
    {
        Time.timeScale = scale;
        Time.fixedDeltaTime = _fixedStep * scale; // physics keeps its rate, so his punches still land
        SetPlayer(AnimatorUpdateMode.UnscaledTime);
    }

    private void SetPlayer(AnimatorUpdateMode mode)
    {
        if (_player != null && _player.updateMode != mode) _player.updateMode = mode;
    }

    private void Stop()
    {
        if (_left <= 0f && Time.fixedDeltaTime == _fixedStep) return;
        _left = 0f;
        if (Time.timeScale > 0f) Time.timeScale = 1f; // at 0 a menu or a loading screen has it, and will put it back
        Time.fixedDeltaTime = _fixedStep;
        SetPlayer(AnimatorUpdateMode.Normal);
    }
}
