using Steamworks;
using UnityEngine;

/// <summary>
/// Keeps the Steam connection open and unlocks achievements. Creates itself, so no scene needs it. When Steam isn't
/// running every call quietly does nothing, so the game plays the same without it.
///
/// The IDs must match the API names in Steamworks App Admin > Stats &amp; Achievements.
/// </summary>
public class SteamAchievements : MonoBehaviour
{
    public const string FirstMerge = "FIRST_MERGE";
    public const string MaxTierGem = "MAX_TIER_GEM";
    public const string UltraRareGauntlet = "ULTRARARE_GAUNTLET";
    public const string BossDemon = "BOSS_DEMON";
    public const string BossHellLord = "BOSS_HELL_LORD";
    public const string FlawlessChamber = "FLAWLESS_CHAMBER";
    public const string RunComplete = "RUN_COMPLETE";
    // The two hands, the elements, the Guard and Swift gauntlets, the bow, the final boss and the Library.
    public const string TwinStrike = "TWIN_STRIKE";         // set off a reaction with a Twin Strike
    public const string Elementalist = "ALL_REACTIONS";     // every one of the seven reactions, over any number of runs
    public const string ChainReaction = "CHAIN_REACTION";   // a reaction from build-up a dying enemy passed on
    public const string Parry = "PERFECT_PARRY";            // parry a blow with a Guard gauntlet
    public const string StepAndJab = "STEP_AND_JAB";        // Attunement in a Swift gauntlet: the jab out of a quick step
    public const string LongShot = "LONG_SHOT";             // kill with an arrow from 20 m or more
    public const string BossShadow = "BOSS_SHADOW";         // defeat the Unfinished Knight
    public const string Inscribed = "FIRST_INSCRIBE";       // inscribe a Codex page
    public const string BloodPrice = "BLOOD_PRICE";       // make an offering at the blood altar
    public const string Keepsake = "ACCESSORY_MAX";         // rank an accessory up to III

    private const uint AppId = 4694770;

    private static SteamAchievements _instance;
    private static bool _ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        GameObject host = new GameObject("[SteamAchievements]");
        _instance = host.AddComponent<SteamAchievements>();
        DontDestroyOnLoad(host);
    }

    /// <summary>Unlocks an achievement once; Steam shows its own popup.</summary>
    public static void Unlock(string id)
    {
        Debug.Log($"[Steam] Achievement earned: {id} (Steam running: {_ready})");
        if (!_ready) return;

        if (SteamUserStats.GetAchievement(id, out bool alreadyUnlocked) && alreadyUnlocked) return;

        if (SteamUserStats.SetAchievement(id)) SteamUserStats.StoreStats();
        else Debug.LogWarning($"[Steam] Steam doesn't know the achievement {id}. Add and publish it in App Admin.");
    }

    private void Awake()
    {
#if UNITY_EDITOR && !STEAM_IN_EDITOR
        // Once connected, Steam shows "playing" (and counts playtime) until the editor itself closes.
        // Add STEAM_IN_EDITOR to Scripting Define Symbols to test achievements in the editor.
        Debug.Log("[Steam] Skipped in the editor.");
        return;
#endif
        try
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            // Started from the .exe rather than from Steam: hand over to Steam so overlay and achievements work. Not in
            // development builds, so that a local test build can be launched straight from its folder.
            if (SteamAPI.RestartAppIfNecessary(new AppId_t(AppId)))
            {
                Application.Quit();
                return;
            }
#endif
            _ready = SteamAPI.Init();
            Debug.Log($"[Steam] Connected: {_ready}");
        }
        catch (System.DllNotFoundException e)
        {
            Debug.LogWarning($"[Steam] steam_api library is missing, so Steam features are off: {e.Message}");
        }
    }

    private void Update()
    {
        if (_ready) SteamAPI.RunCallbacks();
    }

    private void OnDestroy()
    {
        if (_ready) SteamAPI.Shutdown();
        _ready = false;
        _instance = null;
    }
}
