using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Owns the single checkpoint save. It bootstraps itself, so no scene needs to contain it and
/// no prefab needs wiring up: the first scene that loads creates it and it survives from there.
///
/// The save is written at two moments: when a chamber is cleared (once what the clear set moving has
/// stopped), and on arriving in a level of the run. Nothing else writes it.
/// It exists so a player who quits mid-session can be put back where they were, so there is no
/// manual save and no load menu; the main menu's Play button resumes it.
///
/// Dying deletes the save (see PlayerHealth.HandleDeath), which is what stops a resume from
/// being used to undo a death.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    /// <summary>Raised after the save is written or deleted, so the main menu can refresh.</summary>
    public static event System.Action OnSaveStateChanged;

    /// <summary>
    /// Raised only when a checkpoint is actually written to disk. This is what drives the
    /// on-screen "Auto-saving" indicator, so it must not fire on deletes or skipped saves.
    /// </summary>
    public static event System.Action OnCheckpointSaved;

    private readonly List<string> _visitedLevels = new List<string>();
    private string _currentSceneName;
    private bool _isRestoring;
    private bool _checkpointQueued;

    public bool HasSave => SaveSystem.HasSave();

    /// <summary>True if the player has set foot in this level during the current run.</summary>
    public bool HasVisited(string levelName) => _visitedLevels.Contains(levelName);

    /// <summary>True while a save is being applied. Checkpoints are ignored during this.</summary>
    public bool IsRestoring => _isRestoring;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        GameObject host = new GameObject("[SaveManager]");
        host.AddComponent<SaveManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        _currentSceneName = SceneManager.GetActiveScene().name;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // Arriving in a level of the run (through the last one's portal, or from the hellgate) is a checkpoint, so quitting
    // on the far side of a portal resumes there rather than back in the room the last save was written in.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _currentSceneName = scene.name;
        if (!_isRestoring && RunTracker.LevelDepth(scene.name) > 0) StartCoroutine(SaveOnArrival(scene.name));
    }

    private IEnumerator SaveOnArrival(string scene)
    {
        // Once the player has landed and has control: by then the gear is back on and they stand on the spawn point.
        yield return null;
        PlayerSpawnTeleportEffect spawn = FindFirstObjectByType<PlayerSpawnTeleportEffect>();
        for (float waited = 0f; spawn != null && spawn.IsPlaying && waited < MaxSettleSeconds; waited += Time.unscaledDeltaTime)
            yield return null;

        if (!_isRestoring && !_checkpointQueued && scene == _currentSceneName) WriteCheckpoint($"arrived in '{scene}'");
    }

    #region Checkpoints

    /// <summary>
    /// Called by EnemySpawner when a chamber is cleared.
    ///
    /// The write is deferred to the end of the frame because the caller is still changing the
    /// world when it fires (opening doors, spawning the reward), and the snapshot needs their
    /// final state.
    /// </summary>
    /// <param name="settle">
    /// What the clear set moving (the chamber's doors, the boss arena's rising floor). The save waits for them to
    /// finish, so the player's position is recorded in the room as it ends up: a resume snaps them straight to their
    /// end state, and a position taken before the boss floor rose put the player under it, into the spikes.
    /// </param>
    public void RecordCheckpoint(string reason, IList<Animator> settle = null)
    {
        if (_isRestoring || _checkpointQueued) return;

        _checkpointQueued = true;
        StartCoroutine(WriteCheckpointWhenSettled(reason, settle));
    }

    private IEnumerator WriteCheckpointWhenSettled(string reason, IList<Animator> settle)
    {
        string scene = _currentSceneName;
        yield return null; // the trigger is set this frame; the transition starts on the next

        for (float waited = 0f; waited < MaxSettleSeconds && StillMoving(settle); waited += Time.unscaledDeltaTime)
            yield return null;

        _checkpointQueued = false;
        if (!_isRestoring && scene == _currentSceneName) WriteCheckpoint(reason);
    }

    private const float MaxSettleSeconds = 10f;

    private static bool StillMoving(IList<Animator> animators)
    {
        if (animators == null) return false;
        foreach (Animator a in animators) if (IsMoving(a)) return true;
        return false;
    }

    /// <summary>
    /// True while an animator has somewhere still to go: a trigger not yet taken (the boss floor's transition waits for
    /// an exit time first), a transition, or a clip not yet played through.
    /// </summary>
    public static bool IsMoving(Animator a)
    {
        if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.type == AnimatorControllerParameterType.Trigger && a.GetBool(p.nameHash)) return true;
        return a.IsInTransition(0) || a.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f;
    }

    private bool WriteCheckpoint(string reason)
    {
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health == null)
        {
            Debug.Log($"[SaveManager] Skipped the checkpoint ({reason}): no player in '{_currentSceneName}'.");
            return false;
        }

        if (health.IsDead)
        {
            Debug.Log($"[SaveManager] Skipped the checkpoint ({reason}): the player is dead.");
            return false;
        }

        if (!_visitedLevels.Contains(_currentSceneName)) _visitedLevels.Add(_currentSceneName);

        GameSaveData data = Capture(health);
        bool written = SaveSystem.Write(data);
        MetaProgress.Save(); // the ink, Compendium and accessory picks that go with this checkpoint

        if (written)
        {
            Debug.Log($"[SaveManager] Checkpoint reached ({reason}): {data.GetSummary()}");
            OnSaveStateChanged?.Invoke();
            OnCheckpointSaved?.Invoke();
        }

        return written;
    }

    #endregion

    #region Public API

    /// <summary>
    /// Resumes the checkpoint. The saved scene is always reloaded, so enemies, doors and props
    /// start from a known state before the snapshot is applied on top.
    /// </summary>
    public bool ResumeFromCheckpoint()
    {
        if (_isRestoring)
        {
            Debug.LogWarning("[SaveManager] A resume is already in progress.");
            return false;
        }

        if (!SaveSystem.TryRead(out GameSaveData data))
        {
            Debug.LogWarning("[SaveManager] There is no checkpoint to resume.");
            return false;
        }

        StartCoroutine(RestoreRoutine(data));
        return true;
    }

    /// <summary>Clears the run tracking and the save file. Call this when starting a fresh run.</summary>
    public void StartNewRun()
    {
        _visitedLevels.Clear();
        SaveSystem.Delete();
        OnSaveStateChanged?.Invoke();
    }

    /// <summary>Discards the save. Called on death so a run cannot be resumed past it.</summary>
    public void DeleteSave()
    {
        SaveSystem.Delete();
        OnSaveStateChanged?.Invoke();
    }

    /// <summary>Reads the save without applying it, for a summary line on the main menu.</summary>
    public GameSaveData PeekSave() => SaveSystem.Peek();

    #endregion

    #region Capture

    private GameSaveData Capture(PlayerHealth health)
    {
        GameSaveData data = new GameSaveData
        {
            sceneName = _currentSceneName,
            visitedLevels = new List<string>(_visitedLevels),
            settled = true,
        };

        // --- Stats ---
        data.currentHealth = health.CurrentHealth;
        data.maxHealthAtSave = health.MaxHealth;
        data.currentPoise = health.CurrentPoise;
        data.currentPotions = health.CurrentPotions;

        PlayerStamina stamina = health.GetComponent<PlayerStamina>();
        if (stamina == null) stamina = FindFirstObjectByType<PlayerStamina>();
        if (stamina != null) data.currentStamina = stamina.CurrentStamina;

        PlayerMana mana = FindFirstObjectByType<PlayerMana>();
        if (mana != null) data.currentMana = mana.CurrentMana;

        // --- Position ---
        Transform playerTransform = health.transform;
        data.SetPosition(playerTransform.position);
        data.playerYaw = playerTransform.eulerAngles.y;

        // Keep the telemetry run ID so quitting and resuming stays one run in the sheet.
        if (MetricsTracker.Instance != null) data.runID = MetricsTracker.Instance.CurrentRunID;

        // The meta game's view of the run, so a resume doesn't refill revives or re-arm the accessory.
        if (RunTracker.Instance != null) data.run = RunTracker.Instance.Snapshot();

        // --- Chamber progress ---
        EnemySpawner[] spawners = FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None);
        foreach (EnemySpawner spawner in spawners)
        {
            spawner.CollectClearedChambers(data.clearedChambers, data.chambersWithUnclaimedReward);
        }

        // --- Equipment ---
        if (PersistentEquipment.Instance != null)
        {
            // Refresh the backpack from the live UI first so the snapshot matches what the
            // player is actually wearing, then copy it out as prefab names.
            if (InventoryManager.Instance != null)
            {
                PersistentEquipment.Instance.SaveEquipment(InventoryManager.Instance);
            }

            PersistentEquipment.Instance.WriteTo(data);
        }
        else
        {
            Debug.LogWarning("[SaveManager] No PersistentEquipment in the scene, so gear will not be saved.");
        }

        return data;
    }

    #endregion

    #region Restore

    private IEnumerator RestoreRoutine(GameSaveData data)
    {
        _isRestoring = true;
        Time.timeScale = 1f;

        _visitedLevels.Clear();
        if (data.visitedLevels != null) _visitedLevels.AddRange(data.visitedLevels);

        if (MetricsTracker.Instance != null) MetricsTracker.Instance.ResumeRun(data.runID);

        // 1. Load the saved level from scratch.
        AsyncOperation load = SceneManager.LoadSceneAsync(data.sceneName);
        if (load == null)
        {
            Debug.LogError($"[SaveManager] Could not load the scene '{data.sceneName}'. " +
                           "Is it in the Build Settings scene list?");
            _isRestoring = false;
            yield break;
        }

        while (!load.isDone) yield return null;

        // Let every Awake/Start in the fresh scene run before touching anything.
        //
        // This wait is also what brings the Backpack (PersistentEquipment) into existence when
        // resuming from the main menu: the Backpack lives in the gameplay scenes, so there is no
        // instance to write the gear into until after this point. Writing it any earlier silently
        // dropped the entire loadout and the player spawned with default gauntlets.
        yield return null;

        // 2. Gear: fill the backpack from the save, then rebuild the character screen from it.
        if (PersistentEquipment.Instance == null)
        {
            Debug.LogError($"[SaveManager] '{data.sceneName}' has no PersistentEquipment (Backpack) " +
                           "object, so the saved gear cannot be restored. Every level that can be " +
                           "resumed into needs the Backpack prefab in it.");
        }
        else
        {
            PersistentEquipment.Instance.ReadFrom(data);

            // This also recalculates max health/stamina from the restored gems.
            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.ReloadFromBackpack();
            }
            else
            {
                Debug.LogError($"[SaveManager] '{data.sceneName}' has no InventoryManager, " +
                               "so the saved gear could not be put back on.");
            }
        }

        // Give the OnStatsCalculated listeners a frame to apply the new maximums.
        yield return null;

        // 3. Vitals, now that the maximums are correct.
        PlayerHealth health = FindFirstObjectByType<PlayerHealth>();
        if (health != null)
        {
            health.RestoreState(data.currentHealth, data.currentPoise, data.currentPotions);
        }
        else
        {
            Debug.LogWarning($"[SaveManager] No PlayerHealth in '{data.sceneName}', so vitals were not restored.");
        }

        PlayerStamina stamina = FindFirstObjectByType<PlayerStamina>();
        if (stamina != null) stamina.RestoreState(data.currentStamina);

        PlayerMana mana = FindFirstObjectByType<PlayerMana>();
        if (mana != null) mana.RestoreState(data.currentMana);

        // 4. Chamber progress: cleared rooms go straight to how they ended (doors open, the boss floor risen), so
        //    the room is in its final shape before the player is put into it.
        //    Saves from before the checkpoint waited for that recorded the player on the floor as it was when the
        //    room was cleared: whatever they stood on is noted first, and they go wherever it goes.
        Vector3 at = data.GetPosition();
        Transform stoodOn = null;
        Vector3 stoodOnFrom = default;
        if (!data.settled)
        {
            Physics.SyncTransforms();
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                stoodOn = hit.transform;
                stoodOnFrom = stoodOn.position;
            }
        }

        RestoreChambers(data);
        Physics.SyncTransforms();
        if (stoodOn != null) at += stoodOn.position - stoodOnFrom;

        // 5. Position. This runs last so it overrides the PlayerSpawn teleport that
        //    PlayerPersistence performs on every scene load.
        if (health != null) health.TeleportTo(at, data.playerYaw);

        // 6. The run as the meta game counts it: kills, rooms, revives left, the accessory's pick.
        if (data.run != null && data.run.valid) RunTracker.Ensure().Restore(data.run);

        _currentSceneName = data.sceneName;
        if (!_visitedLevels.Contains(_currentSceneName)) _visitedLevels.Add(_currentSceneName);

        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        _isRestoring = false;
        Debug.Log($"[SaveManager] Resumed: {data.GetSummary()}");
    }

    private void RestoreChambers(GameSaveData data)
    {
        if (data.clearedChambers == null || data.clearedChambers.Count == 0) return;

        EnemySpawner[] spawners = FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None);
        if (spawners.Length == 0)
        {
            Debug.LogWarning($"[SaveManager] '{data.sceneName}' has no EnemySpawner, " +
                             "so cleared-chamber progress could not be restored.");
            return;
        }

        foreach (string chamberName in data.clearedChambers)
        {
            bool rewardStillAvailable = data.chambersWithUnclaimedReward != null &&
                                        data.chambersWithUnclaimedReward.Contains(chamberName);

            bool matched = false;
            foreach (EnemySpawner spawner in spawners)
            {
                if (spawner.RestoreChamberState(chamberName, rewardStillAvailable)) matched = true;
            }

            if (!matched)
            {
                Debug.LogWarning($"[SaveManager] The save lists a cleared chamber '{chamberName}' " +
                                 $"that does not exist in '{data.sceneName}'. It was skipped.");
            }
        }
    }

    #endregion
}
