using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The run in progress, as the meta game sees it: started at the hellgate (or picked back up from a checkpoint), it pays
/// Soul Ink for kills, cleared rooms and bosses, counts what the worn accessory has done, and spends the Epilogue
/// page's revives. A death or the ending closes it: the run's numbers go to <see cref="MetaProgress"/> and the hub shows
/// them. Ink is the player's the moment it's collected, so dying keeps every drop.
/// </summary>
public class RunTracker : MonoBehaviour
{
    public static RunTracker Instance { get; private set; }

    // Ink paid, before the Inkwell page
    private const int InkPerKill = 2;
    private const int InkPerElite = 8;
    private const int InkPerBoss = 60;
    private const int InkPerRoom = 6;

    // Obols, the run's money (spent at the peddler)
    private const int ObolsPerKill = 2;
    private const int ObolsPerElite = 6;
    private const int ObolsPerBoss = 30;
    private const int ObolsPerRoom = 4;

    /// <summary>Rolled once per run: where things that move from run to run (the peddler) turn up. Kept in the save so a
    /// resumed run finds them where they were.</summary>
    public int Seed { get; private set; }

    /// <summary>The run's money, for the peddler. Gone with the run.</summary>
    public int Obols { get; private set; }

    public void AddObols(int n) => Obols += Mathf.Max(0, n);

    public bool SpendObols(int n)
    {
        if (n < 0 || Obols < n) return false;
        Obols -= n;
        return true;
    }

    public bool Active { get; private set; }
    public int Kills { get; private set; }
    public int Rooms { get; private set; }
    public int Bosses { get; private set; }
    public int InkEarned { get; private set; }
    public int Depth { get; private set; }
    public int RevivesLeft { get; private set; }

    /// <summary>How many times this run the worn accessory has made its pick for the player.</summary>
    public int AccessoryUses;

    /// <summary>What the knight gave the blood altar this run (one offering a run, see <see cref="BloodAltarUI"/>), and
    /// whether the Rare gauntlet the stamina offering promised is still owed.</summary>
    public enum Pact { None, Health, Mana, Stamina }
    public Pact BloodPact { get; private set; }
    public bool RareGauntletOwed { get; private set; }

    public void MakePact(Pact pact)
    {
        BloodPact = pact;
        RareGauntletOwed = pact == Pact.Stamina;
    }

    /// <summary>The stamina offering: true once, for the next gauntlet chest opened.</summary>
    public bool TakeRareGauntlet()
    {
        if (!RareGauntletOwed) return false;
        RareGauntletOwed = false;
        return true;
    }
    private float _started;
    private float _inkRemainder;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        Ensure();
        // Played straight into a level (the editor, a checkpoint): that's a run too.
        Scene scene = SceneManager.GetActiveScene();
        Instance.OnSceneLoaded(scene, LoadSceneMode.Single);
    }

    public static RunTracker Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("[RunTracker]");
        DontDestroyOnLoad(go);
        return Instance = go.AddComponent<RunTracker>();
    }

    private void OnEnable()
    {
        BaseEnemy.OnAnyEnemyDied += OnEnemyDied;
        EnemySpawner.ChamberCleared += OnRoomCleared;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        BaseEnemy.OnAnyEnemyDied -= OnEnemyDied;
        EnemySpawner.ChamberCleared -= OnRoomCleared;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnApplicationQuit() => MetaProgress.Save();

    /// <summary>A new run, from the hellgate.</summary>
    public void Begin()
    {
        Active = true;
        Kills = Rooms = Bosses = InkEarned = Depth = 0;
        AccessoryUses = 0;
        BloodPact = Pact.None;
        RareGauntletOwed = false;
        _inkRemainder = 0f;
        RevivesLeft = Mathf.RoundToInt(MetaCatalog.Amount(MetaCatalog.PageEffect.Revive));
        Obols = AccessoryEffects.StartingObols(); // the Ferryman's Purse
        Seed = Random.Range(1, int.MaxValue);
        _started = Time.time;
    }

    /// <summary>Closes the run (a death, or the ending) and hands its numbers to the meta save. Safe to call twice.</summary>
    public void End(bool won)
    {
        if (!Active) return;
        Active = false;
        MetaCatalog.Accessory worn = MetaCatalog.Worn;
        MetaProgress.RecordRun(new MetaProgress.RunSummary
        {
            won = won,
            depth = Mathf.Max(1, Depth),
            kills = Kills,
            rooms = Rooms,
            bosses = Bosses,
            inkEarned = InkEarned,
            seconds = Time.time - _started,
            accessory = worn != null ? worn.Id : "",
            accessoryXp = worn != null ? Rooms : 0,
        });
    }

    /// <summary>The run's counts, kept in the checkpoint save so a resume carries on the same run.</summary>
    [System.Serializable]
    public class RunSnapshot
    {
        public bool valid;
        public int kills, rooms, bosses, inkEarned, depth, revivesLeft, accessoryUses, statRewardsThisLevel, obols, seed;
        public float seconds, inkRemainder;
        public int bloodPact;
        public bool rareGauntletOwed;
    }

    public RunSnapshot Snapshot() => new RunSnapshot
    {
        valid = Active,
        kills = Kills, rooms = Rooms, bosses = Bosses, inkEarned = InkEarned, depth = Depth,
        revivesLeft = RevivesLeft, accessoryUses = AccessoryUses, statRewardsThisLevel = StatRewardsThisLevel, obols = Obols, seed = Seed,
        seconds = Time.time - _started, inkRemainder = _inkRemainder,
        bloodPact = (int)BloodPact, rareGauntletOwed = RareGauntletOwed,
    };

    /// <summary>Drops the run without recording it (New Game erased the game it belonged to).</summary>
    public void Forget() => Active = false;

    /// <summary>Picks a saved run back up: without this, a resume started it over (revives refilled, the
    /// accessory's one pick re-armed, the rooms before the quit lost to its rank).</summary>
    public void Restore(RunSnapshot s)
    {
        if (s == null || !s.valid) return;
        Active = true;
        Kills = s.kills; Rooms = s.rooms; Bosses = s.bosses; InkEarned = s.inkEarned;
        Depth = Mathf.Max(s.depth, LevelDepth(SceneManager.GetActiveScene().name));
        RevivesLeft = s.revivesLeft;
        AccessoryUses = s.accessoryUses;
        StatRewardsThisLevel = s.statRewardsThisLevel;
        Obols = s.obols;
        if (s.seed != 0) Seed = s.seed; // older saves had none: keep the one this load rolled
        BloodPact = (Pact)s.bloodPact;
        RareGauntletOwed = s.rareGauntletOwed;
        _inkRemainder = s.inkRemainder;
        _started = Time.time - s.seconds;
    }

    /// <summary>The Epilogue page: the death is struck out, once per rank per run.</summary>
    public bool TryRevive()
    {
        if (!Active || RevivesLeft <= 0) return false;
        RevivesLeft--;
        return true;
    }

    public static int LevelDepth(string scene) => scene switch
    {
        "Dungeon Level" => 1,
        "Cave Level" => 2,
        "Hell Level" => 3,
        _ => 0,
    };

    /// <summary>Stat-gem rewards opened on this level (the Bookmark's first-of-the-level bonus).</summary>
    public int StatRewardsThisLevel;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        MetaProgress.Save(); // first sightings and kills since the last save
        StatRewardsThisLevel = 0;
        int depth = LevelDepth(scene.name);
        if (depth == 0) return;
        if (!Active) Begin(); // picked up from a checkpoint: a run all the same
        Depth = Mathf.Max(Depth, depth);
    }

    private void OnEnemyDied(BaseEnemy enemy)
    {
        if (enemy != null) MetaProgress.AddKill(enemy.GetType().Name); // the Compendium counts every kill
        if (!Active || enemy == null) return;
        Kills++;
        bool boss = enemy is DemonBoss || enemy is HellLord || enemy is InkShadow;
        if (boss) Bosses++;
        bool elite = enemy is EliteEnemy;
        // Soul Ink is the Library's: earned quietly here, counted there. What spills out for the knight is Obols.
        MetaProgress.AddInk(Pay(boss ? InkPerBoss : elite ? InkPerElite : InkPerKill));
        int obols = boss ? ObolsPerBoss : elite ? ObolsPerElite : ObolsPerKill;
        InkDrops.Spill(InkCounter.Currency.Obols, enemy.transform.position + Vector3.up, obols, boss ? 18 : elite ? 8 : 3);
    }

    private void OnRoomCleared()
    {
        if (!Active) return;
        Rooms++;
        MetaProgress.AddInk(Pay(InkPerRoom));
        AddObols(ObolsPerRoom);
        InkCounter.Flash(InkCounter.Currency.Obols);
        AccessoryEffects.RollTheDie(this);
        MetaProgress.Save();
    }

    /// <summary>The Gambler's Die rolled a six: Soul Ink, banked for the Library (its banner says how much).</summary>
    public void Jackpot(int ink) => MetaProgress.AddInk(Pay(ink));

    // The Inkwell page's bonus, keeping the fractions so small payouts still add up.
    private int Pay(int baseInk)
    {
        float exact = baseInk * (1f + MetaCatalog.Amount(MetaCatalog.PageEffect.InkGain)) + _inkRemainder;
        int whole = Mathf.FloorToInt(exact);
        _inkRemainder = exact - whole;
        InkEarned += whole;
        return whole;
    }
}
