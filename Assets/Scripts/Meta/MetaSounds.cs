using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The hub's FMOD events (bank:/Master, folder Meta; the sources are in HellBent-FMOD/Assets/Meta). Until an event is
/// built into the banks, a near-enough existing one plays instead, so nothing goes silent or throws.
/// </summary>
public static class MetaSounds
{
    public const string Ink = "event:/Meta/Ink_Collect";
    public const string Inscribe = "event:/Meta/Inscribe";
    public const string Purchase = "event:/Meta/Purchase";
    public const string PageTurn = "event:/Meta/Page_Turn";
    public const string Banner = "event:/Meta/Banner";
    public const string Revive = "event:/Meta/Revive";
    public const string GateOpen = "event:/Meta/Gate_Open";
    public const string Denied = "event:/UI/UI_Error";

    // The pause menu's own (the old UI sounds stand in if these are ever missing)
    public const string PauseOpen = "event:/UI/Pause_Open";
    public const string PauseMove = "event:/UI/Pause_Move";
    public const string PauseConfirm = "event:/UI/Pause_Confirm";
    public const string PauseClose = "event:/UI/Pause_Close";

    private static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>
    {
        { Ink, "event:/Gems/Gem_Pickup" },
        { Inscribe, "event:/Gems/Gem_Socket" },
        { Purchase, "event:/Gems/Gem_Merge" },
        { PageTurn, "event:/UI/UI_Open" },
        { Banner, "event:/Player/Player_Level_Up" },
        { Revive, "event:/Gems/Reward_Release" },
        { GateOpen, "event:/Environment/Teleport" },
        { PauseOpen, "event:/UI/UI_Open" },
        { PauseMove, "event:/UI/UI_Hover" },
        { PauseConfirm, "event:/UI/UI_Click" },
        { PauseClose, "event:/UI/UI_Close" },
    };

    private static readonly Dictionary<string, string> Resolved = new Dictionary<string, string>();

    public static void Play(string path) => Play(path, Vector3.zero);

    public static void Play(string path, Vector3 at)
    {
        if (!Resolved.TryGetValue(path, out string use))
        {
            use = path;
            if (FMODUnity.RuntimeManager.StudioSystem.getEvent(path, out _) != FMOD.RESULT.OK && Fallback.TryGetValue(path, out string fb)) use = fb;
            Resolved[path] = use;
        }
        FMODUnity.RuntimeManager.PlayOneShot(use, at);
    }
}
