using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The roguelike loop: the Library (the hub) → the hellgate → Dungeon, Cave, Hell → and back to the Library, by death
/// or by the ending. A run's gear and checkpoint die with it; Soul Ink, the Codex and accessories don't.
/// </summary>
public static class MetaFlow
{
    public const string FirstLevel = "Dungeon Level";

    /// <summary>The knight fell: the run is over the moment he does (quitting on the death screen can't save it).</summary>
    public static void RunLost()
    {
        RunTracker.Ensure().End(false);
        WipeRun();
    }

    /// <summary>The ending: the run is won.</summary>
    public static void RunWon()
    {
        RunTracker.Ensure().End(true);
        WipeRun();
    }

    /// <summary>To the Library (from the death screen, the ending, the menu, the tutorial).</summary>
    public static void GoToHub(bool loadingScreen = true)
    {
        Time.timeScale = 1f;
        if (loadingScreen) LoadingScreen.LoadLevel(LobbyDirector.SceneName);
        else SceneManager.LoadScene(LobbyDirector.SceneName);
    }

    /// <summary>Through the hellgate: a fresh run, at level 1, with plain gauntlets and the worn accessory.</summary>
    public static void BeginRun()
    {
        if (MetricsTracker.Instance != null) MetricsTracker.Instance.StartNewRun();
        WipeRun();
        StoryDialogue.NewRun();
        RunTracker.Ensure().Begin();
        LoadingScreen.LoadLevel(FirstLevel);
    }

    /// <summary>Forgets the run's gear, level, checkpoint and the levels it visited.</summary>
    public static void WipeRun()
    {
        if (SaveManager.Instance != null) SaveManager.Instance.StartNewRun();
        if (PersistentEquipment.Instance != null) PersistentEquipment.Instance.ResetForNewRun();
    }
}
