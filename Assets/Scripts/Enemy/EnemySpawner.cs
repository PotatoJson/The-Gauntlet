using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

[System.Serializable]
public class BossSpawnPoint
{
    [Tooltip("Where this boss will spawn.")]
    public Transform spawnPoint;

    [Tooltip("Which boss prefab to spawn here. Drag one of the prefabs from the EnemySpawner's Global Enemy Prefabs > Boss Prefabs list.")]
    public GameObject bossPrefab;

    // Set when this boss was placed ahead of time to wait for its intro cutscene.
    [System.NonSerialized] public bool placedForIntro;
}

[System.Serializable]
public class ChamberData
{
    public string chamberName = "New Chamber";

    [Tooltip("If true, enemies will spawn immediately when the level starts. No trigger required.")]
    public bool spawnOnStart = false;

    [Tooltip("The trigger collider that the player walks into to start the spawn. Leave blank if Spawn On Start is true.")]
    public List<Collider> chamberTriggers = new List<Collider>();

    [Tooltip("Roll a new fight every run: the spawn points below set the room's difficulty and where enemies stand, " +
             "and the roll picks a fresh mix of enemies for them (see EncounterRoller). Untick for a scripted room " +
             "that must always spawn exactly what's placed.")]
    public bool randomizeEncounter = true;
    [Tooltip("A rolled fight here only uses the enemy types placed in this room: for the first rooms of the game, " +
             "so a new player isn't handed a shield or a spinner before they've thrown ten punches.")]
    public bool onlyPlacedTypes = false;

    [Header("Spawn Point Containers")]
    [Tooltip("Parent GameObject containing all Grunt spawn points. Leave empty if none.")]
    public Transform gruntSpawnPoints;
    [Tooltip("Parent GameObject containing all Elite spawn points. Leave empty if none.")]
    public Transform eliteSpawnPoints;
    [Tooltip("Parent GameObject containing all Peeper spawn points. Leave empty if none.")]
    public Transform peeperSpawnPoints;
    [Tooltip("Parent GameObject containing all Caster spawn points. Leave empty if none.")]
    public Transform casterSpawnPoints;
    [Tooltip("Parent GameObject containing all Shield spawn points. Leave empty if none.")]
    public Transform shieldSpawnPoints;
    [Tooltip("Parent GameObject containing all Spinning spawn points. Leave empty if none.")]
    public Transform spinningSpawnPoints;
    [Tooltip("Parent GameObject containing all Biter spawn points. Leave empty if none.")]
    public Transform biterSpawnPoints;

    [Header("Boss Spawns")]
    [Tooltip("One entry per boss in this chamber. Each entry has its own spawn point and its own prefab, so a chamber can mix different bosses. Leave empty if no boss in this chamber.")]
    public List<BossSpawnPoint> bossSpawns = new List<BossSpawnPoint>();

    [Header("Door Settings")]
    [Tooltip("The Animator for the door that opens when this chamber is cleared.")]
    public List<Animator> chamberDoorAnimators = new List<Animator>();
    public string doorOpenTrigger = "OpenDoor";
    [Tooltip("Gates that shut when the player steps into this chamber: the ways into a route they've now turned down " +
             "(in the Dungeon, the maze and the parkour each shut the other's four gates). They close back to where they " +
             "stand in the scene.")]
    public List<Animator> shutOnEnter = new List<Animator>();

    [Header("Chamber Reward")]
    [Tooltip("Drag the deactivated ChamberRewardTrigger for this room here.")]
    public GameObject chamberRewardObject;

    // Internal State Tracking
    [HideInInspector] public bool hasSpawned = false;
    [HideInInspector] public bool isCleared = false;
    [HideInInspector] public List<GameObject> activeEnemies = new List<GameObject>();
    // Rolled waves still to come; the room isn't clear until they've come and been beaten.
    [System.NonSerialized] public List<List<EncounterRoller.Spawn>> pendingWaves = new List<List<EncounterRoller.Spawn>>();
    [System.NonSerialized] public bool waveIncoming;
    // How many were alive in the room as its latest wave arrived: the next comes when most of those are dead.
    [System.NonSerialized] public int waveSize;
}

public class EnemySpawner : MonoBehaviour
{
    /// <summary>A room's last enemy fell (fired once per room). The run tracker pays Soul Ink for it.</summary>
    public static event System.Action ChamberCleared;

    [Header("Global Enemy Prefabs")]
    public GameObject gruntPrefab;
    public GameObject elitePrefab;
    public GameObject peeperPrefab;
    public GameObject casterPrefab;
    public GameObject shieldPrefab;
    public GameObject spinningPrefab;
    public GameObject biterPrefab;

    [Tooltip("Left empty, this level never rolls one. Set, any rolled room in the level may: they need no spawn points of their own.")]
    public GameObject priestPrefab;
    public GameObject summonerPrefab;
    public GameObject archerPrefab;

    [Tooltip("Pool of boss prefabs available to place in chambers. In each chamber's Boss Spawns list, drag whichever of these prefabs you want at each spawn point.")]
    public List<GameObject> bossPrefabs = new List<GameObject>();

    [Header("Chambers Configuration")]
    [Tooltip("Add and configure your individual chambers here.")]
    public List<ChamberData> chambers = new List<ChamberData>();

    [Header("Difficulty")]
    [Tooltip("Every enemy this level spawns (bosses too) gets this much health: 1 is the prefab's own. The player " +
             "collects gems as the run goes on, so later levels need tougher enemies to stay a fight.")]
    [SerializeField] private float enemyHealthMultiplier = 1f;
    [Tooltip("...and its hits do this much damage: 1 is the prefab's own.")]
    [SerializeField] private float enemyDamageMultiplier = 1f;
    [Tooltip("Potions refilled by each cleared room. The deepest level's rooms are the biggest: it gives more.")]
    [SerializeField] private int potionsPerClear = 1;

    [Header("Random Encounters")]
    [SerializeField, Range(0f, 0.5f), Tooltip("A rolled room's budget varies this much either way from what was placed.")]
    private float encounterBudgetVariance = 0.15f;
    [SerializeField, Tooltip("A rolled room with more enemies than this (plus a couple) comes in waves of about this many.")]
    private int enemiesPerWave = 7;
    [SerializeField, Tooltip("No room comes in more waves than this; a bigger room just has bigger waves.")]
    private int maxWaves = 3;
    [SerializeField, Range(0.3f, 1f), Tooltip("The next wave comes once this much of what's in the room has been killed: before the last of them falls, so the fight never stops to wait.")]
    private float nextWaveAfterKilled = 0.67f;

    // Every enemy comes through here, so the level's difficulty reaches all of them.
    private GameObject SpawnEnemy(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        GameObject enemy = Instantiate(prefab, position, rotation);
        if (!bossPrefabs.Contains(prefab)) FoeFx.Play("Foe_Spawn", position); // the floor flares where each one comes up
        if (enemy.TryGetComponent(out BaseEnemy stats)) stats.ScaleForLevel(enemyHealthMultiplier, enemyDamageMultiplier);
        return enemy;
    }

    /// <summary>
    /// An enemy called up mid-fight by another (a boss's summons): scaled for this level like the rest, and counted
    /// in the summoner's chamber, so the room isn't clear until it's dead too.
    /// </summary>
    public GameObject Summon(GameObject prefab, Vector3 position, Quaternion rotation, GameObject summoner)
    {
        GameObject enemy = SpawnEnemy(prefab, position, rotation);
        ChamberData chamber = chambers.Find(c => c.activeEnemies.Contains(summoner));
        if (chamber != null) chamber.activeEnemies.Add(enemy);
        return enemy;
    }

    // Where each gate that can shut again stands closed: as it was placed in the scene, before anything opened it.
    private readonly Dictionary<Animator, (Vector3 position, Quaternion rotation)> _shutPose =
        new Dictionary<Animator, (Vector3, Quaternion)>();

    private void Awake()
    {
        foreach (ChamberData chamber in chambers)
            foreach (Animator gate in chamber.shutOnEnter)
                if (gate != null) _shutPose[gate] = (gate.transform.localPosition, gate.transform.localRotation);
    }

    /// <summary>Shuts the gates this chamber closes behind a choice of route. Instant when a save is being put back.</summary>
    private void ShutOtherRoutes(ChamberData chamber, bool instant)
    {
        bool any = false;
        foreach (Animator gate in chamber.shutOnEnter)
        {
            if (gate == null || !gate.enabled || !_shutPose.TryGetValue(gate, out var shut)) continue;
            gate.enabled = false; // its clip would hold it open
            Transform t = gate.transform;
            t.DOKill();
            if (instant)
            {
                t.localPosition = shut.position;
                t.localRotation = shut.rotation;
                continue;
            }
            t.DOLocalMove(shut.position, 0.8f).SetEase(Ease.InQuad);
            t.DOLocalRotateQuaternion(shut.rotation, 0.8f).SetEase(Ease.InQuad);
            if (!any) FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Gate_Open", t.position);
            any = true;
        }
    }

    private void Start()
    {
        // Setup triggers for each chamber or spawn initial ones immediately
        for (int i = 0; i < chambers.Count; i++)
        {
            ChamberData chamber = chambers[i];

            PlaceBossesWithIntros(chamber);

            if (chamber.spawnOnStart)
            {
                // Spawn immediately without waiting for a trigger
                SpawnChamberEnemies(chamber);
            }
            else if (chamber.chamberTriggers.Count > 0)
            {
                // Loop through every trigger assigned to this chamber
                foreach (Collider trigger in chamber.chamberTriggers)
                {
                    if (trigger != null)
                    {
                        // Ensure it's correctly marked as a trigger
                        trigger.isTrigger = true;

                        // Attach a helper component directly to the trigger object so it can detect player collision
                        ChamberTriggerListener listener = trigger.gameObject.AddComponent<ChamberTriggerListener>();
                        listener.spawner = this;
                        listener.chamberToSpawn = chamber;
                    }
                }
            }
        }
    }

    private void FixedUpdate()
    {
        // Continuously check active encounters to see if they're cleared
        foreach (ChamberData chamber in chambers)
        {
            if (chamber.hasSpawned && !chamber.isCleared)
            {
                CheckChamberStatus(chamber);
            }
        }
    }

    public void OnChamberTriggerEntered(ChamberData chamber)
    {
        // The listener will call this when the player steps into the trigger
        ShutOtherRoutes(chamber, false); // stepping in is choosing this route
        if (chamber.hasSpawned || chamber.isCleared) return;

        SpawnChamberEnemies(chamber);
    }

    private void SpawnChamberEnemies(ChamberData chamber)
    {
        chamber.hasSpawned = true;

        if (MetricsTracker.Instance != null)
        {
            // Updated to Unity 6 syntax: FindFirstObjectByType
            PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();

            // Now we just directly read CurrentHealth instead of doing math!
            int startingHealth = playerHealth != null ? Mathf.RoundToInt(playerHealth.CurrentHealth) : 100;

            MetricsTracker.Instance.StartChamber(chamber.chamberName, startingHealth);
        }

        if (chamber.randomizeEncounter)
        {
            chamber.pendingWaves = EncounterRoller.Roll(this, chamber, encounterBudgetVariance, enemiesPerWave, maxWaves);
            if (chamber.pendingWaves.Count > 0)
            {
                SpawnWave(chamber, chamber.pendingWaves[0]);
                chamber.pendingWaves.RemoveAt(0);
            }
        }
        else
        {
            SpawnPlaced(chamber);
        }

        // Each boss entry picks its own prefab, so a chamber can spawn several different bosses.
        foreach (BossSpawnPoint bossSpawn in chamber.bossSpawns)
        {
            if (bossSpawn.bossPrefab == null || bossSpawn.spawnPoint == null || bossSpawn.placedForIntro) continue;

            GameObject spawnedBoss = SpawnEnemy(bossSpawn.bossPrefab, bossSpawn.spawnPoint.position, bossSpawn.spawnPoint.rotation);
            chamber.activeEnemies.Add(spawnedBoss);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Roar", bossSpawn.spawnPoint.position);
        }
    }

    private void SpawnWave(ChamberData chamber, List<EncounterRoller.Spawn> wave)
    {
        foreach (EncounterRoller.Spawn spawn in wave)
            chamber.activeEnemies.Add(SpawnEnemy(spawn.Prefab, spawn.Position, spawn.Rotation));

        chamber.waveSize = 0;
        foreach (GameObject enemy in chamber.activeEnemies)
            if (enemy != null && enemy.TryGetComponent(out BaseEnemy stats) && !stats.IsDead()) chamber.waveSize++;
    }

    // A later wave is telegraphed: the floor flares where each one will appear, then they're there. Any spawn too
    // close to the player moves to the room's spawn point farthest from them, so nothing appears on top of them.
    private IEnumerator NextWave(ChamberData chamber)
    {
        chamber.waveIncoming = true;
        List<EncounterRoller.Spawn> wave = chamber.pendingWaves[0];
        chamber.pendingWaves.RemoveAt(0);

        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player != null)
        {
            List<Transform> points = EncounterRoller.SpawnPoints(chamber);
            for (int i = 0; i < wave.Count; i++)
            {
                if (Vector3.Distance(wave[i].Position, player.transform.position) >= 5f || points.Count == 0) continue;

                Transform far = points[0];
                foreach (Transform point in points)
                    if ((point.position - player.transform.position).sqrMagnitude > (far.position - player.transform.position).sqrMagnitude) far = point;
                EncounterRoller.Spawn moved = wave[i];
                moved.Position = EncounterRoller.OnNavMesh(far.position + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f)));
                wave[i] = moved;
            }
        }

        if (wave.Count > 0) FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Teleport", wave[0].Position);
        foreach (EncounterRoller.Spawn spawn in wave) EnemyFx.Impact(spawn.Position, 1.6f, EnemyFx.Hell);
        yield return new WaitForSeconds(0.8f);

        SpawnWave(chamber, wave);
        chamber.waveIncoming = false;
    }

    // The room exactly as it was placed: one enemy on every spawn point.
    private void SpawnPlaced(ChamberData chamber)
    {
        SpawnEnemyType(gruntPrefab, chamber.gruntSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(elitePrefab, chamber.eliteSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(peeperPrefab, chamber.peeperSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(casterPrefab, chamber.casterSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(shieldPrefab, chamber.shieldSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(spinningPrefab, chamber.spinningSpawnPoints, chamber.activeEnemies);
        SpawnEnemyType(biterPrefab, chamber.biterSpawnPoints, chamber.activeEnemies);
    }

    // A boss with an intro cutscene is already standing there when the player arrives.
    private void PlaceBossesWithIntros(ChamberData chamber)
    {
        if (chamber.isCleared) return;

        foreach (BossSpawnPoint bossSpawn in chamber.bossSpawns)
        {
            if (bossSpawn.bossPrefab == null || bossSpawn.spawnPoint == null) continue;

            BossIntroCutscene intro = bossSpawn.bossPrefab.GetComponent<BossIntroCutscene>();
            if (intro == null || !intro.PlaysInThisScene) continue;

            GameObject boss = SpawnEnemy(bossSpawn.bossPrefab, bossSpawn.spawnPoint.position, bossSpawn.spawnPoint.rotation);
            boss.GetComponent<BossIntroCutscene>().Arm(this, chamber);
            chamber.activeEnemies.Add(boss);
            bossSpawn.placedForIntro = true;
        }
    }

    private void SpawnEnemyType(GameObject prefab, Transform container, List<GameObject> enemyList)
    {
        // If there's no prefab assigned or the chamber doesn't use this enemy type, skip
        if (prefab == null || container == null) return;

        // If the container has no children, use the container itself as a single spawn point
        if (container.childCount == 0)
        {
            GameObject spawnedEnemy = SpawnEnemy(prefab, container.position, container.rotation);
            enemyList.Add(spawnedEnemy);
        }
        else
        {
            // If it has children, iterate through them and spawn at each child's location
            foreach (Transform spawnPoint in container)
            {
                GameObject spawnedEnemy = SpawnEnemy(prefab, spawnPoint.position, spawnPoint.rotation);
                enemyList.Add(spawnedEnemy);
            }
        }
    }

    private void CheckChamberStatus(ChamberData chamber)
    {
        // Clean out any destroyed enemies from the list (since they get Destroy()'d on death)
        chamber.activeEnemies.RemoveAll(enemy => enemy == null);

        if (chamber.waveIncoming) return;
        if (chamber.pendingWaves.Count > 0)
        {
            int alive = 0;
            foreach (GameObject enemy in chamber.activeEnemies)
                if (enemy.TryGetComponent(out BaseEnemy stats) && !stats.IsDead()) alive++;
            if (alive <= Mathf.RoundToInt(chamber.waveSize * (1f - nextWaveAfterKilled))) StartCoroutine(NextWave(chamber));
            return;
        }

        // If there are no active enemies left, the chamber is complete
        if (chamber.activeEnemies.Count == 0)
        {
            chamber.isCleared = true;
            OnChamberCleared(chamber);
        }
    }

    private void OnChamberCleared(ChamberData chamber)
    {
        Debug.Log($"<color=green>Chamber Cleared: {chamber.chamberName}</color>");
        StoryDialogue.ChamberCleared();
        ChamberCleared?.Invoke();

        // Every cleared room refills a potion (more where the level says so). It used to come from the reward pickup, and the later levels have
        // few of those, so the hardest fights were the ones with no healing left. Before the save, so it keeps it.
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        for (int i = 0; i < potionsPerClear && player != null; i++) player.AddPotion();
        InteractableHighlight.ShowNear(player != null ? player.transform.position : transform.position);

        // Clearing a room is a checkpoint (arriving in a level is the other). It's written once the doors (and the boss
        // arena's rising floor) opened below have finished moving.
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RecordCheckpoint($"cleared '{chamber.chamberName}'", chamber.chamberDoorAnimators);
        }

        if (MetricsTracker.Instance != null)
        {
            PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
            int endingHealth = playerHealth != null ? Mathf.RoundToInt(playerHealth.CurrentHealth) : 100;

            // Pass required 'died' and optional 'enemyName' arguments
            MetricsTracker.Instance.EndChamber(endingHealth, false, "None");
        }

        // Open the associated doors
        // One sound per chamber: some chambers open eight gates at once.
        if (chamber.chamberDoorAnimators.Count > 0 && chamber.chamberDoorAnimators[0] != null)
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Gate_Open", chamber.chamberDoorAnimators[0].transform.position);
        }
        foreach (Animator doorAnim in chamber.chamberDoorAnimators)
        {
            if (doorAnim != null)
            {
                doorAnim.SetTrigger(chamber.doorOpenTrigger);
            }
        }

        // Enable the reward object
        if (chamber.chamberRewardObject != null)
        {
            chamber.chamberRewardObject.SetActive(true);
        }
    }
    // Add this method to the EnemySpawner class
    public void ForceClearChamber(int chamberIndex)
    {
        if (chamberIndex < 0 || chamberIndex >= chambers.Count)
        {
            Debug.LogError($"ForceClearChamber: Invalid chamber index {chamberIndex}.");
            return;
        }

        ChamberData chamber = chambers[chamberIndex];
        if (chamber.isCleared) return; // already done: clearing again would put its reward back for a second claim
        // Clear all enemies in the chamber
        foreach (GameObject enemy in chamber.activeEnemies)
        {
            if (enemy != null)
            {
                Destroy(enemy);
            }
        }
        chamber.activeEnemies.Clear();
        chamber.pendingWaves.Clear();

        // Mark the chamber as cleared
        chamber.isCleared = true;

        // Open doors or perform any additional logic for a cleared chamber
        OnChamberCleared(chamber);
    }

    /// <summary>
    /// Re-applies a chamber's cleared state from a save file: despawns anything that already
    /// spawned, seals the room so it never spawns again, and opens its doors. Deliberately
    /// does NOT re-run OnChamberCleared, because that would fire duplicate telemetry.
    /// </summary>
    /// <param name="chamberName">The ChamberData name recorded in the save.</param>
    /// <param name="rewardStillAvailable">
    /// True if the reward was still on the floor when the player saved, so it should be put back.
    /// </param>
    public bool RestoreChamberState(string chamberName, bool rewardStillAvailable)
    {
        foreach (ChamberData chamber in chambers)
        {
            if (chamber.chamberName != chamberName) continue;

            foreach (GameObject enemy in chamber.activeEnemies)
            {
                if (enemy != null) Destroy(enemy);
            }
            chamber.activeEnemies.Clear();
        chamber.pendingWaves.Clear();

            chamber.hasSpawned = true;
            chamber.isCleared = true;

            // Switch the entry triggers off so walking back through them does nothing.
            foreach (Collider trigger in chamber.chamberTriggers)
            {
                if (trigger != null) trigger.enabled = false;
            }

            // Straight to how the clear left them (doors open, the boss floor risen), not replayed: the player is put
            // back where they stood in the finished room, and a floor still rising would pass up through them.
            foreach (Animator doorAnim in chamber.chamberDoorAnimators)
            {
                if (doorAnim == null) continue;
                doorAnim.SetTrigger(chamber.doorOpenTrigger);
                // A second at a time: the wait for the exit time, the transition, then the clip.
                for (int step = 0; step < 20 && SaveManager.IsMoving(doorAnim); step++) doorAnim.Update(1f);
            }
            // A route reward already taken (chamber 2's): its gates stay open. Which one isn't saved, so both open here and
            // the next room's restore shuts the route not taken.
            if (!rewardStillAvailable && chamber.chamberRewardObject != null)
                foreach (ChamberRewardTrigger reward in chamber.chamberRewardObject.GetComponentsInChildren<ChamberRewardTrigger>(true))
                    reward.OpenGates(true);
            ShutOtherRoutes(chamber, true); // a route taken stays taken

            if (chamber.chamberRewardObject != null)
            {
                chamber.chamberRewardObject.SetActive(rewardStillAvailable);
            }

            Debug.Log($"[EnemySpawner] Restored cleared chamber '{chamberName}' " +
                      $"(reward available: {rewardStillAvailable}).");
            return true;
        }

        return false;
    }

    /// <summary>Chamber names this spawner currently considers cleared, for the save file.</summary>
    public void CollectClearedChambers(List<string> clearedNames, List<string> unclaimedRewardNames)
    {
        foreach (ChamberData chamber in chambers)
        {
            if (!chamber.isCleared || string.IsNullOrEmpty(chamber.chamberName)) continue;

            if (!clearedNames.Contains(chamber.chamberName)) clearedNames.Add(chamber.chamberName);

            // A group of rewards (chamber 2's, one per route) is waiting only while one of them is still there.
            bool rewardWaiting = chamber.chamberRewardObject != null && chamber.chamberRewardObject.activeSelf
                                 && chamber.chamberRewardObject.GetComponentInChildren<ChamberRewardTrigger>() != null;
            if (rewardWaiting && !unclaimedRewardNames.Contains(chamber.chamberName))
            {
                unclaimedRewardNames.Add(chamber.chamberName);
            }
        }
    }
}


// -----------------------------------------------------------------------------------------
// Helper Component: Automatically attached to each trigger at runtime.
// It catches standard Unity Rigidbody physics triggered by the player.
// -----------------------------------------------------------------------------------------
public class ChamberTriggerListener : MonoBehaviour
{
    public EnemySpawner spawner;
    public ChamberData chamberToSpawn;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && spawner != null && chamberToSpawn != null)
        {
            spawner.OnChamberTriggerEntered(chamberToSpawn);
        }
    }
}