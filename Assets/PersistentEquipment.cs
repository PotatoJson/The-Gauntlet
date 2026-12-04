using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Serialization;
using UnityEngine.SceneManagement;

public class PersistentEquipment : MonoBehaviour
{
    public static PersistentEquipment Instance;

    public bool hasSavedData = false;

    [Header("Master Gem Database")]
    [Tooltip("Drag EVERY gem prefab in your game here so the Backpack can always find them!")]
    public List<GameObject> masterGemDatabase = new List<GameObject>();

    [Header("Master Gauntlet Database")]
    [Tooltip("Drag EVERY gauntlet prefab in your game here so a save file can be turned back into real gauntlets. " +
             "Right-click this component's header and pick 'Auto-Populate Prefab Databases' to fill both lists automatically.")]
    public List<GameObject> masterGauntletDatabase = new List<GameObject>();

    [Header("Saved Primary")]
    public GameObject primaryGauntletPrefab;
    public GauntletRarity primaryRarity;
    public List<GameObject> primaryGems = new List<GameObject>();
    public List<int> primaryGemTiers = new List<int>(); // parallel to primaryGems
    [FormerlySerializedAs("ultimateGemPrefab")]
    public GameObject primarySkillGemPrefab;
    public int primarySkillGemTier = 1;

    [Header("Saved Secondary")]
    public GameObject secondaryGauntletPrefab;
    public GauntletRarity secondaryRarity;
    public List<GameObject> secondaryGems = new List<GameObject>();
    public List<int> secondaryGemTiers = new List<int>(); // parallel to secondaryGems
    public GameObject secondarySkillGemPrefab;
    public int secondarySkillGemTier = 1;

    [Header("Saved Pouch")]
    public List<GameObject> pouchGems = new List<GameObject>();
    public List<int> pouchGemTiers = new List<int>(); // parallel to pouchGems

    [Header("Saved Progression")]
    [Tooltip("The player's level and EXP, carried between levels alongside the gear. Filled in " +
             "automatically from the EXP bar - these values are a live readout, not settings.")]
    public int playerLevel = 1;
    public float playerExp = 0f;
    public float expToNextLevel = 100f;

    [Header("Shrines")]
    [Tooltip("Keys of the shrines already used this run (filled in automatically).")]
    public List<string> usedShrines = new List<string>();

    /// <summary>
    /// Forgets everything carried over from a previous play session: gauntlets, gems, skill gems, level and
    /// used shrines. The Backpack survives scene loads (and a trip back to the main menu), so a new run or
    /// the tutorial must wipe it first or they would start with the last session's gear. The master gem
    /// and gauntlet lists are settings, not saved data, and are left alone.
    /// </summary>
    public void ResetForNewRun()
    {
        hasSavedData = false;

        primaryGauntletPrefab = null;
        primaryRarity = default;
        primaryGems.Clear();
        primaryGemTiers.Clear();
        primarySkillGemPrefab = null;
        primarySkillGemTier = 1;

        secondaryGauntletPrefab = null;
        secondaryRarity = default;
        secondaryGems.Clear();
        secondaryGemTiers.Clear();
        secondarySkillGemPrefab = null;
        secondarySkillGemTier = 1;

        pouchGems.Clear();
        pouchGemTiers.Clear();

        playerLevel = 1;
        playerExp = 0f;
        expToNextLevel = 0f; // 0 = "keep the bar's own default"

        usedShrines.Clear();
    }

    public bool IsShrineUsed(string key) => usedShrines.Contains(key);

    public void MarkShrineUsed(string key)
    {
        if (!usedShrines.Contains(key)) usedShrines.Add(key);
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.ForceLoadOnSpawn();
        }
    }

    public void SaveEquipment(InventoryManager inv)
    {
        hasSavedData = true;

        primaryGauntletPrefab = inv.activePrimaryPrefab;
        secondaryGauntletPrefab = inv.activeSecondaryPrefab;

        // Pass 'true' everywhere below: the character screen is usually switched off when we
        // save (level transitions, autosaves), and the default search skips inactive objects.
        GauntletManager pManager = inv.primaryGauntlet.GetComponentInChildren<GauntletManager>(true);
        GauntletManager sManager = inv.secondaryGauntlet.GetComponentInChildren<GauntletManager>(true);

        if (pManager != null) primaryRarity = pManager.currentRarity;
        if (sManager != null) secondaryRarity = sManager.currentRarity;

        // 1. Clear old gems and save the new ones
        primaryGems.Clear();
        secondaryGems.Clear();
        primaryGemTiers.Clear();
        secondaryGemTiers.Clear();

        ExtractGems(inv.primaryGauntlet, primaryGems, primaryGemTiers);
        ExtractGems(inv.secondaryGauntlet, secondaryGems, secondaryGemTiers);

        // 2. Save Skill Gems
        primarySkillGemPrefab = ExtractSkillGem(pManager, out primarySkillGemTier);
        secondarySkillGemPrefab = ExtractSkillGem(sManager, out secondarySkillGemTier);

        inv.SavePouch(this);

        // 3. Level and EXP ride along with the gear, so they survive a level transition too.
        CaptureProgression();

        Debug.Log("Equipment successfully saved to the Backpack!");
    }

    #region Progression

    /// <summary>Reads the player's level and EXP off the EXP bar into the backpack.</summary>
    public void CaptureProgression()
    {
        ProgressBarCircle bar = ProgressBarCircle.Instance;
        if (bar == null) return;

        playerLevel = bar.currentLevel;
        playerExp = bar.currentExp;
        expToNextLevel = bar.expToNextLevel;
    }

    /// <summary>
    /// Pushes the stored level and EXP back onto the EXP bar. Called by the bar itself when it
    /// starts, so a bar spawned fresh in a new level picks up where the last one left off.
    /// </summary>
    public void ApplyProgression(ProgressBarCircle bar)
    {
        if (bar == null || !hasSavedData) return;

        bar.currentLevel = Mathf.Max(1, playerLevel);
        bar.currentExp = playerExp;
        if (expToNextLevel > 0f) bar.expToNextLevel = expToNextLevel;
    }

    #endregion

    private GameObject ExtractSkillGem(GauntletManager gm, out int tier)
    {
        tier = 1;
        if (gm == null || gm.SkillSlot == null) return null;

        SkillSlotManager skillSlot = gm.SkillSlot.GetComponent<SkillSlotManager>();
        if (skillSlot == null) return null;

        // Ask the slot what it is really holding. Reading CurrentSkillGem directly would report a
        // skill gem the player had already dragged back out, which then reappeared on load.
        DraggableGem equipped = skillSlot.GetEquippedSkillGem();
        if (equipped == null || equipped.LinkedGemData == null) return null;

        tier = equipped.Tier;
        GameObject prefab = FindPrefabForGemData(equipped.LinkedGemData);
        if (prefab == null)
        {
            Debug.LogError($"[PersistentEquipment] The equipped skill gem '{equipped.LinkedGemData.Name}' " +
                           "is not in the Master Gem Database, so it cannot be saved or carried between " +
                           "levels. Right-click this component and run 'Auto-Populate Prefab Databases'.");
        }

        return prefab;
    }

    /// <summary>Finds the project prefab whose DraggableGem points at the same GemData asset.</summary>
    public GameObject FindPrefabForGemData(GemData gemData)
    {
        if (gemData == null) return null;

        foreach (GameObject projectPrefab in masterGemDatabase)
        {
            if (projectPrefab == null) continue;

            DraggableGem prefabGem = projectPrefab.GetComponent<DraggableGem>();
            if (prefabGem != null && prefabGem.LinkedGemData == gemData) return projectPrefab;
        }

        // A gem that can drop as a reward must be restorable too. The reward pool is the list that
        // actually gets maintained, so fall back to it when this database is missing a gem.
        RewardMenuManager rewards = RewardMenuManager.Instance;
        if (rewards != null)
        {
            foreach (GameObject poolPrefab in rewards.allGemPrefabs)
            {
                if (poolPrefab == null) continue;

                DraggableGem poolGem = poolPrefab.GetComponent<DraggableGem>();
                if (poolGem != null && poolGem.LinkedGemData == gemData) return poolPrefab;
            }
        }

        return null;
    }

    private void ExtractGems(Transform gauntletParent, List<GameObject> gemList, List<int> tierList)
    {
        GauntletManager gm = gauntletParent.GetComponentInChildren<GauntletManager>(true);
        if (gm != null)
        {
            // The finger sockets in order, then the wrist socket's infusion as one more entry (InventoryManager restores it).
            var slots = new List<GameObject>(gm.fingerSlots) { gm.InfusionSlot };
            foreach (GameObject slot in slots)
            {
                if (slot == null)
                {
                    gemList.Add(null);
                    tierList.Add(1);
                    continue;
                }

                DraggableGem gem = slot.GetComponentInChildren<DraggableGem>(true);

                if (gem != null && gem.LinkedGemData != null)
                {
                    // Match the equipped gem to our Master Database
                    GameObject prefab = FindPrefabForGemData(gem.LinkedGemData);

                    if (prefab == null)
                    {
                        Debug.LogError($"[PersistentEquipment] The equipped gem '{gem.LinkedGemData.Name}' " +
                                       "is not in the Master Gem Database, so it cannot be saved or carried " +
                                       "between levels. Right-click this component and run " +
                                       "'Auto-Populate Prefab Databases'.");
                    }

                    // A null keeps this slot's index aligned even when the lookup failed.
                    gemList.Add(prefab);
                    tierList.Add(gem.Tier);
                }
                else
                {
                    // Empty slot, save a null space to keep index alignment perfect
                    gemList.Add(null);
                    tierList.Add(1);
                }
            }
        }
    }

    #region Disk Save Support

    /// <summary>Copies the backpack contents into a save payload as plain prefab names.</summary>
    public void WriteTo(GameSaveData data)
    {
        if (data == null) return;

        data.primaryGauntletName = PrefabName(primaryGauntletPrefab);
        data.primaryRarity = (int)primaryRarity;
        data.primaryGemNames = ToNames(primaryGems);
        data.primaryGemTiers = new List<int>(primaryGemTiers);
        data.primarySkillGemName = PrefabName(primarySkillGemPrefab);
        data.primarySkillGemTier = primarySkillGemTier;
        data.usedShrines = new List<string>(usedShrines);

        data.secondaryGauntletName = PrefabName(secondaryGauntletPrefab);
        data.secondaryRarity = (int)secondaryRarity;
        data.secondaryGemNames = ToNames(secondaryGems);
        data.secondaryGemTiers = new List<int>(secondaryGemTiers);
        data.secondarySkillGemName = PrefabName(secondarySkillGemPrefab);
        data.secondarySkillGemTier = secondarySkillGemTier;

        data.pouchGemNames = ToNames(pouchGems);
        data.pouchGemTiers = new List<int>(pouchGemTiers);

        // Read the bar one last time so a checkpoint always stores the level as it stands.
        CaptureProgression();

        data.playerLevel = playerLevel;
        data.playerExp = playerExp;
        data.expToNextLevel = expToNextLevel;
    }

    /// <summary>
    /// Rebuilds the backpack from a save payload. InventoryManager then spawns the real
    /// gauntlets and gems from these prefab references exactly as it does between levels.
    /// </summary>
    public void ReadFrom(GameSaveData data)
    {
        if (data == null) return;

        hasSavedData = true;

        // The single most likely setup mistake: without this list nothing can be rebuilt, and the
        // player would load in with no gauntlets at all rather than an obvious error.
        if (masterGauntletDatabase == null || masterGauntletDatabase.Count == 0)
        {
            Debug.LogError("[PersistentEquipment] The Master Gauntlet Database is empty, so saved gear " +
                           "cannot be restored. Right-click this component and run " +
                           "'Auto-Populate Prefab Databases'.");
        }

        primaryGauntletPrefab = FindGauntletPrefab(data.primaryGauntletName);
        primaryRarity = ToRarity(data.primaryRarity);
        primaryGems = ToPrefabs(data.primaryGemNames);
        primaryGemTiers = data.primaryGemTiers != null ? new List<int>(data.primaryGemTiers) : new List<int>(); // old saves: empty = tier 1
        primarySkillGemPrefab = FindGemPrefab(data.primarySkillGemName);
        primarySkillGemTier = Mathf.Max(1, data.primarySkillGemTier);
        usedShrines = data.usedShrines != null ? new List<string>(data.usedShrines) : new List<string>();

        secondaryGauntletPrefab = FindGauntletPrefab(data.secondaryGauntletName);
        secondaryRarity = ToRarity(data.secondaryRarity);
        secondaryGems = ToPrefabs(data.secondaryGemNames);
        secondaryGemTiers = data.secondaryGemTiers != null ? new List<int>(data.secondaryGemTiers) : new List<int>();
        secondarySkillGemPrefab = FindGemPrefab(data.secondarySkillGemName);
        secondarySkillGemTier = Mathf.Max(1, data.secondarySkillGemTier);

        pouchGems = ToPrefabs(data.pouchGemNames);
        pouchGemTiers = data.pouchGemTiers != null ? new List<int>(data.pouchGemTiers) : new List<int>();

        // The EXP bar reads these back out of here when it starts in the restored scene.
        playerLevel = Mathf.Max(1, data.playerLevel);
        playerExp = data.playerExp;
        if (data.expToNextLevel > 0f) expToNextLevel = data.expToNextLevel;

        ApplyProgression(ProgressBarCircle.Instance);
    }

    public GameObject FindGemPrefab(string prefabName)
    {
        // Same fallback as FindPrefabForGemData: the reward pool covers gems missing from the database.
        RewardMenuManager rewards = RewardMenuManager.Instance;
        if (rewards != null && !string.IsNullOrEmpty(prefabName))
        {
            foreach (GameObject prefab in masterGemDatabase)
            {
                if (prefab != null && prefab.name == prefabName) return prefab;
            }
            foreach (GameObject prefab in rewards.allGemPrefabs)
            {
                if (prefab != null && prefab.name == prefabName) return prefab;
            }
        }

        return FindInDatabase(masterGemDatabase, prefabName, "gem");
    }

    public GameObject FindGauntletPrefab(string prefabName)
    {
        return FindInDatabase(masterGauntletDatabase, prefabName, "gauntlet");
    }

    private static GameObject FindInDatabase(List<GameObject> database, string prefabName, string label)
    {
        if (string.IsNullOrEmpty(prefabName) || database == null) return null;

        foreach (GameObject prefab in database)
        {
            if (prefab != null && prefab.name == prefabName) return prefab;
        }

        Debug.LogWarning($"[PersistentEquipment] Loaded a save that wants the {label} prefab '{prefabName}', " +
                         $"but it is not in the master {label} database. That slot will come back empty.");
        return null;
    }

    private static string PrefabName(GameObject prefab)
    {
        return prefab != null ? prefab.name : string.Empty;
    }

    private static List<string> ToNames(List<GameObject> prefabs)
    {
        List<string> names = new List<string>();
        if (prefabs == null) return names;

        // Empty slots are stored as empty strings so the slot indexes stay aligned.
        foreach (GameObject prefab in prefabs) names.Add(PrefabName(prefab));
        return names;
    }

    private List<GameObject> ToPrefabs(List<string> names)
    {
        List<GameObject> prefabs = new List<GameObject>();
        if (names == null) return prefabs;

        foreach (string name in names) prefabs.Add(FindGemPrefab(name));
        return prefabs;
    }

    private static GauntletRarity ToRarity(int value)
    {
        return System.Enum.IsDefined(typeof(GauntletRarity), value)
            ? (GauntletRarity)value
            : GauntletRarity.Common;
    }

    #endregion

#if UNITY_EDITOR
    /// <summary>
    /// Editor convenience: scans the project for every gem and gauntlet prefab so the two
    /// master databases don't have to be filled in by hand (and can't silently fall behind
    /// when someone adds a new gem).
    /// </summary>
    [ContextMenu("Auto-Populate Prefab Databases")]
    private void AutoPopulatePrefabDatabases()
    {
        List<GameObject> gems = new List<GameObject>();
        List<GameObject> gauntlets = new List<GameObject>();

        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            if (prefab.GetComponent<DraggableGem>() != null) gems.Add(prefab);
            else if (prefab.GetComponent<GauntletManager>() != null) gauntlets.Add(prefab);
        }

        masterGemDatabase = gems;
        masterGauntletDatabase = gauntlets;

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log($"[PersistentEquipment] Auto-populated {gems.Count} gem prefab(s) and {gauntlets.Count} gauntlet prefab(s).");
    }
#endif
}
