using System.Collections;
using UnityEngine;

/// <summary>
/// The Library, the hub between runs. Arriving here closes whatever run was going (an abandoned one counts as lost),
/// wipes its gear, and, if a run just ended, opens the chapter summary. The NPCs and the hellgate do the rest.
/// </summary>
public class LobbyDirector : MonoBehaviour
{
    public const string SceneName = "Lobby";

    private void Start()
    {
        Time.timeScale = 1f;
        MetaProgress.SetFlag("Library"); // from now on Continue leads straight back here
        if (RunTracker.Instance != null && RunTracker.Instance.Active) MetaFlow.RunLost(); // walked out of a run (menu → Library)
        MetaFlow.WipeRun();
        StartCoroutine(Arrive());
    }

    private IEnumerator Arrive()
    {
        yield return new WaitForSeconds(1.2f); // the spawn effect first
        if (MetaProgress.UnseenRun != null) RunSummaryUI.Open(MetaProgress.UnseenRun);
    }
}
