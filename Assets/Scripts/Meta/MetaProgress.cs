using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Everything that outlives a run: Soul Ink, the Codex pages inscribed at the Scribe, the accessories bought from the
/// Binder (and how far each has ranked up), which one is worn, and a few lifetime numbers. Kept in meta.json in the
/// persistent data folder, apart from the run's checkpoint save, so a death that wipes the checkpoint keeps all this.
/// </summary>
public static class MetaProgress
{
    [Serializable]
    private class Entry { public string id; public int value; }

    [Serializable]
    public class RunSummary
    {
        public bool won;
        public int depth;          // 1 Dungeon, 2 Cave, 3 Hell
        public int kills;
        public int rooms;
        public int bosses;
        public int inkEarned;
        public float seconds;
        public string accessory = "";
        public int accessoryXp;    // gained this run
        public int accessoryRankBefore;
        public int accessoryRankAfter;
    }

    [Serializable]
    private class Data
    {
        public int ink;
        public int lifetimeInk;
        public List<Entry> pages = new List<Entry>();        // Codex upgrades: id -> rank
        public List<string> owned = new List<string>();      // accessories bought
        public List<Entry> accessoryXp = new List<Entry>();  // accessory id -> xp
        public string equipped = "";
        public int runs, deaths, wins, deepest;
        public RunSummary lastRun;
        public bool lastRunUnseen;
        // The Compendium: what has been seen (by kind), what's new since it was last read, and kills per foe.
        public List<string> seenGems = new List<string>(), seenGauntlets = new List<string>(), seenFoes = new List<string>();
        public List<string> fresh = new List<string>();
        public List<Entry> kills = new List<Entry>();
        // Where the player is in the opening: New Game was pressed, and the things that only happen once.
        public bool begun;
        public List<string> flags = new List<string>();
    }

    private static Data _data;
    private static string FilePath => Path.Combine(Application.persistentDataPath, "meta.json");

    /// <summary>Soul Ink went up or down (new total).</summary>
    public static event Action<int> InkChanged;
    /// <summary>A page was inscribed, an accessory bought or worn: anything the hub's screens show.</summary>
    public static event Action Changed;

    private static Data D
    {
        get
        {
            if (_data != null) return _data;
            try
            {
                if (File.Exists(FilePath)) _data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Meta] Couldn't read meta.json, starting a fresh one: " + e.Message);
            }
            return _data ??= new Data();
        }
    }

    public static void Save()
    {
        if (_data == null) return;
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data, true)); }
        catch (Exception e) { Debug.LogWarning("[Meta] Couldn't write meta.json: " + e.Message); }
    }

    // ---------------- The story so far (what the title screen's Continue and New Game go by)
    /// <summary>A once-only thing that has happened: the tutorial done, a hub NPC met.</summary>
    // Saves from before these were kept here had them in PlayerPrefs; those still count until a New Game.
    public static bool Flag(string id) => D.flags.Contains(id) || (!D.begun && PlayerPrefs.GetInt(id, 0) == 1);

    public static void SetFlag(string id)
    {
        if (D.flags.Contains(id)) return;
        D.flags.Add(id);
        Save();
    }

    /// <summary>The opening is behind the player: Continue goes to the Library, with no prologue and no tutorial.</summary>
    public static bool LibraryReached => Flag("Library") || Flag("TutorialDone") || D.runs > 0 || D.pages.Count > 0 || D.owned.Count > 0;

    /// <summary>There is a game to go back to (and one New Game would erase).</summary>
    public static bool HasGame => D.begun || LibraryReached || D.lifetimeInk > 0;

    /// <summary>
    /// A true new game: everything kept between runs, and the run's checkpoint, go. They are copied to a dated folder
    /// in Backups first, and if that can't be done nothing is erased (returns false).
    /// </summary>
    public static bool NewGame()
    {
        try
        {
            Save(); // what's in memory but not written yet belongs in the backup
            string dir = Path.Combine(Application.persistentDataPath, "Backups", DateTime.Now.ToString("yyyy-MM-dd_HHmmss"));
            foreach (string file in new[] { FilePath, SaveSystem.SavePath })
            {
                if (!File.Exists(file)) continue;
                Directory.CreateDirectory(dir);
                File.Copy(file, Path.Combine(dir, Path.GetFileName(file)), true);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[Meta] Couldn't back up the old game, so nothing was erased: " + e);
            return false;
        }

        _data = new Data { begun = true };
        Save();
        InkChanged?.Invoke(0);
        Changed?.Invoke();
        return true;
    }

    // ---------------- Soul Ink
    public static int Ink => D.ink;
    public static int LifetimeInk => D.lifetimeInk;

    public static void AddInk(int amount)
    {
        if (amount <= 0) return;
        D.ink += amount;
        D.lifetimeInk += amount;
        InkChanged?.Invoke(D.ink);
    }

    public static bool Spend(int amount)
    {
        if (amount < 0 || D.ink < amount) return false;
        D.ink -= amount;
        InkChanged?.Invoke(D.ink);
        Save();
        return true;
    }

    // ---------------- Codex pages (permanent upgrades)
    public static int Rank(string pageId) => Get(D.pages, pageId);

    public static bool Inscribe(MetaCatalog.Page page)
    {
        int rank = Rank(page.Id);
        if (rank >= page.MaxRank || !Spend(page.Cost(rank))) return false;
        Set(D.pages, page.Id, rank + 1);
        Save();
        Changed?.Invoke();
        return true;
    }

    // ---------------- Accessories
    public static bool Owns(string id) => D.owned.Contains(id);
    public static string Equipped => Owns(D.equipped) ? D.equipped : "";
    public static int AccessoryXp(string id) => Get(D.accessoryXp, id);
    public static int AccessoryRank(string id) => MetaCatalog.RankForXp(AccessoryXp(id));

    public static bool Buy(MetaCatalog.Accessory a)
    {
        if (Owns(a.Id) || !Spend(a.Price)) return false;
        D.owned.Add(a.Id);
        if (string.IsNullOrEmpty(Equipped)) D.equipped = a.Id; // the first one bought is worn straight away
        Save();
        Changed?.Invoke();
        return true;
    }

    public static void Equip(string id)
    {
        D.equipped = id != null && Owns(id) ? id : "";
        Save();
        Changed?.Invoke();
    }

    // ---------------- Runs
    public static int Runs => D.runs;
    public static int Deaths => D.deaths;
    public static int Wins => D.wins;
    public static int Deepest => D.deepest;

    /// <summary>The run that just ended, until the hub has shown it (then null).</summary>
    public static RunSummary UnseenRun => D.lastRunUnseen ? D.lastRun : null;
    public static void MarkRunSeen() { D.lastRunUnseen = false; Save(); }

    public static void RecordRun(RunSummary run)
    {
        D.runs++;
        if (run.won) D.wins++; else D.deaths++;
        D.deepest = Mathf.Max(D.deepest, run.depth);

        if (!string.IsNullOrEmpty(run.accessory))
        {
            run.accessoryRankBefore = AccessoryRank(run.accessory);
            Set(D.accessoryXp, run.accessory, AccessoryXp(run.accessory) + run.accessoryXp);
            run.accessoryRankAfter = AccessoryRank(run.accessory);
            if (run.accessoryRankAfter >= MetaCatalog.MaxAccessoryRank) SteamAchievements.Unlock(SteamAchievements.Keepsake);
        }

        D.lastRun = run;
        D.lastRunUnseen = true;
        Save();
        Changed?.Invoke();
    }

    // ---------------- The Compendium
    public enum Kind { Gem, Gauntlet, Foe }

    private static List<string> Seen(Kind kind) => kind == Kind.Gem ? D.seenGems : kind == Kind.Gauntlet ? D.seenGauntlets : D.seenFoes;

    public static bool HasSeen(Kind kind, string id) => !string.IsNullOrEmpty(id) && Seen(kind).Contains(id);

    /// <summary>Records a first sight (saved with the next scene change). Marks it new for the Compendium.</summary>
    public static void See(Kind kind, string id)
    {
        if (string.IsNullOrEmpty(id) || Seen(kind).Contains(id)) return;
        Seen(kind).Add(id);
        D.fresh.Add(kind + ":" + id);
    }

    public static bool IsFresh(Kind kind, string id) => D.fresh.Contains(kind + ":" + id);
    public static void MarkRead(Kind kind, string id) => D.fresh.Remove(kind + ":" + id);
    public static int FreshCount(Kind kind) { int n = 0; string p = kind + ":"; foreach (string f in D.fresh) if (f.StartsWith(p)) n++; return n; }

    public static int Kills(string foe) => Get(D.kills, foe);
    public static void AddKill(string foe) { See(Kind.Foe, foe); Set(D.kills, foe, Kills(foe) + 1); }

#if UNITY_EDITOR
    /// <summary>Editor/debug: wipe all meta progress.</summary>
    public static void ResetAll() { _data = new Data(); Save(); InkChanged?.Invoke(0); Changed?.Invoke(); }
#endif

    private static int Get(List<Entry> list, string id)
    {
        foreach (Entry e in list) if (e.id == id) return e.value;
        return 0;
    }

    private static void Set(List<Entry> list, string id, int value)
    {
        foreach (Entry e in list) if (e.id == id) { e.value = value; return; }
        list.Add(new Entry { id = id, value = value });
    }
}
