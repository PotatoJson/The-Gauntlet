using UnityEngine;

/// <summary>
/// The size settings (Settings > Gameplay): how big what floats over an enemy is drawn (its status boxes and element
/// counter), its health bar, and the story's words (narration, subtitles, the pages, what an NPC says). Each is small,
/// medium (the default) or large, kept in PlayerPrefs.
/// </summary>
public static class UiSize
{
    public enum Kind { Status, HealthBar, Subtitle }

    private static readonly string[] Keys = { "StatusUISize", "HealthBarSize", "SubtitleSize" };
    private static readonly float[][] Scales =
    {
        new[] { 0.75f, 1f, 1.35f }, // status
        new[] { 0.75f, 1f, 1.4f },  // health bars
        new[] { 0.8f, 1f, 1.3f },   // words
    };
    private static readonly int[] Cache = { -1, -1, -1 };

    /// <summary>0 small, 1 medium, 2 large.</summary>
    public static int Get(Kind kind)
    {
        int i = (int)kind;
        return Cache[i] >= 0 ? Cache[i] : Cache[i] = Mathf.Clamp(PlayerPrefs.GetInt(Keys[i], 1), 0, 2);
    }

    public static void Set(Kind kind, int size)
    {
        int i = (int)kind;
        Cache[i] = Mathf.Clamp(size, 0, 2);
        PlayerPrefs.SetInt(Keys[i], Cache[i]);
    }

    /// <summary>What to multiply its size by.</summary>
    public static float Scale(Kind kind) => Scales[(int)kind][Get(kind)];
}
