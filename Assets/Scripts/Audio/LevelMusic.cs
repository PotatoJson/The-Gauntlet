using System.Collections.Generic;
using FMOD.Studio;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The music: a track for each scene, and the boss track while a boss's health bar is up (the final boss's in Hell). Every
/// track fades in as it starts and out over its last seconds (so a loop doesn't cut back to the top), a change of track
/// crossfades, and reloading the same level after a death keeps the track playing. Each start shows the Now Playing card.
/// It creates itself at startup and survives scene loads, so no scene needs wiring: add a scene to the table to give it
/// music. The events are routed through the Music bus, so the Music Volume setting reaches them. Tracks: Kevin MacLeod (incompetech.com), CC BY 4.0.
/// </summary>
public class LevelMusic : MonoBehaviour
{
    private const string Folder = "event:/Music/";
    private static readonly Dictionary<string, string> TrackByScene = new Dictionary<string, string>
    {
        { "MainMenu", Folder + "Music_Menu" },
        { LobbyDirector.SceneName, Folder + "Music_Library" },
        { ArrivalTutorial.SceneName, Folder + "Music_Dungeon" },
        { "Dungeon Level", Folder + "Music_Dungeon" },
        { "Cave Level", Folder + "Music_Cave" },
        { "Hell Level", Folder + "Music_Hell" },
    };
    private const string BossTrack = Folder + "Music_Boss", FinalBossTrack = Folder + "Music_FinalBoss";
    private const string FinalBossScene = "Hell Level";

    // What the Now Playing card says for each.
    private const string Composer = "Kevin MacLeod";
    private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
    {
        { Folder + "Music_Menu", "Leaving Home" },
        { Folder + "Music_Library", "SCP-x6x (Hopes)" },
        { Folder + "Music_Dungeon", "Morgana Rides" },
        { Folder + "Music_Cave", "SCP-x2x (Unseen Presence)" },
        { Folder + "Music_Hell", "Feral Angel Waltz" },
        { Folder + "Music_Boss", "Burn The World Waltz" },
        { Folder + "Music_FinalBoss", "Crusade - Heavy Industry" },
    };

    private const float CrossfadeSeconds = 1.5f; // one track to another
    private const float IntroSeconds = 2.5f, OutroSeconds = 3f; // the start and end of a track, every time round

    private EventInstance _current, _leaving;
    private string _currentPath;
    private float _currentVolume, _leavingVolume;
    private int _lastPosition;
    private NowPlayingCard _card;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var host = new GameObject("[LevelMusic]");
        DontDestroyOnLoad(host);
        host.AddComponent<LevelMusic>();
    }

    private void Awake()
    {
        var prefab = Resources.Load<NowPlayingCard>("UI/NowPlaying");
        if (prefab == null) return;
        _card = Instantiate(prefab);
        DontDestroyOnLoad(_card.gameObject);
    }

    private void Update()
    {
        string want = Wanted();
        if (want != _currentPath) SwitchTo(want);

        float step = Time.unscaledDeltaTime / CrossfadeSeconds; // pause and hit-stop don't hold the fade
        if (_current.isValid())
        {
            _currentVolume = Mathf.Min(1f, _currentVolume + step);
            _current.getTimelinePosition(out int position);
            if (position + 1000 < _lastPosition) Announce(_currentPath); // round to the top again
            _lastPosition = position;
            _current.setVolume(_currentVolume * Envelope(_current, position));
        }
        if (_leaving.isValid())
        {
            _leavingVolume -= step;
            _leaving.getTimelinePosition(out int position);
            if (_leavingVolume > 0f) _leaving.setVolume(_leavingVolume * Envelope(_leaving, position));
            else Release(ref _leaving);
        }
    }

    // Up over the first seconds of the track, down over its last.
    private static float Envelope(EventInstance instance, int position)
    {
        instance.getDescription(out EventDescription description);
        description.getLength(out int length);
        float t = position / 1000f, left = (length - position) / 1000f;
        return Mathf.Clamp01(t / IntroSeconds) * (length > 0 ? Mathf.Clamp01(left / OutroSeconds) : 1f);
    }

    private static string Wanted()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (BossHealthBar.Instance != null && BossHealthBar.Instance.IsShowing)
            return scene == FinalBossScene ? FinalBossTrack : BossTrack;
        return TrackByScene.TryGetValue(scene, out string path) ? path : null;
    }

    private void SwitchTo(string path)
    {
        Release(ref _leaving); // a third change mid-fade: the oldest just stops
        _leaving = _current;
        _leavingVolume = _currentVolume;
        _current = default;
        _currentPath = path;
        _currentVolume = 0f;
        _lastPosition = 0;
        if (path == null) return;

        _current = FMODUnity.RuntimeManager.CreateInstance(path);
        _current.setVolume(0f);
        _current.start();
        Announce(path);
    }

    private void Announce(string path)
    {
        if (_card != null && Titles.TryGetValue(path, out string title)) _card.Show(title, Composer);
    }

    private static void Release(ref EventInstance instance)
    {
        if (!instance.isValid()) return;
        instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        instance.release();
        instance = default;
    }

    private void OnDestroy()
    {
        Release(ref _current);
        Release(ref _leaving);
    }
}
