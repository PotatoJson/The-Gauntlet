using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Dungeon's maze (chamber 4): a new layout every run (seeded by the run, so a reloaded save has the same one). The
/// room is a grid of cells inside its outer walls; a carved maze joins every cell, a few extra walls come down so fights
/// don't get trapped in dead ends, and the openings at the gates always stay clear. The walls are the Maze Wall prefab
/// (it carves itself out of the navmesh, so enemies find their way round whatever was built). The hand-made inner walls
/// and the torches on them are put away, new torches go up on the new walls, and props a wall lands on are put away. If
/// anything's missing, the hand-made maze stays.
///
/// Its ways in and out are walls of fog, as in Dark Souls. The real gateways are walled up from inside; the fog in the
/// entrance gateway carries the knight to a random cell, and a second fog stands at the dead end farthest (by the maze's
/// paths) from it, which carries him out past the exit gate and counts the room as cleared.
/// </summary>
public class WalledMaze : MonoBehaviour
{
    [Header("The room")]
    [Tooltip("Inside corners of the outer walls (x, z).")]
    [SerializeField] private Vector2 min = new Vector2(-83.78f, 33.49f), max = new Vector2(-38.29f, 79.07f);
    [SerializeField] private int columns = 8, rows = 8;
    [Tooltip("Height the walls stand at (their pivot).")]
    [SerializeField] private float wallY = -5.57f;
    [Tooltip("Points (x, z) that must stay open: in the gateways, so the way in and out is never walled up.")]
    [SerializeField] private Vector2[] keepOpen = { new Vector2(-38.3f, 56.4f), new Vector2(-78.4f, 79.1f) };
    [Range(0f, 0.5f), Tooltip("Share of the maze's walls that come down besides, to make loops.")]
    [SerializeField] private float extraOpenings = 0.15f;

    [Header("Pieces")]
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private GameObject torchPrefab;
    [SerializeField] private Vector3 torchScale = Vector3.one;
    [Tooltip("Height of a torch on the wall, and one on every this many walls.")]
    [SerializeField] private float torchY = -2f;
    [SerializeField] private int torchEvery = 4;

    [Header("The hand-made maze (put away when a new one is built)")]
    [SerializeField] private List<GameObject> handMadeWalls = new List<GameObject>();
    [SerializeField] private List<GameObject> handMadeTorches = new List<GameObject>();
    [Tooltip("Props on the floor: any a new wall lands on is put away.")]
    [SerializeField] private List<GameObject> props = new List<GameObject>();

    [Header("Fog gates (the ways in and out)")]
    [Tooltip("The fog in the entrance gateway: through it, a random cell inside.")]
    [SerializeField] private FogGate entranceFog;
    [Tooltip("The fog put at the far end of the maze each run.")]
    [SerializeField] private GameObject exitFogPrefab;
    [Tooltip("Where the way out comes out: past the exit gate, facing on.")]
    [SerializeField] private Transform exitSpot;
    [Tooltip("Walls across the real gateways, from inside (switched on when the maze is built).")]
    [SerializeField] private List<GameObject> gatewaySeals = new List<GameObject>();
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("This room in the spawner's chambers: stepping in starts it, the way out clears it.")]
    [SerializeField] private int chamberIndex = 4;
    [Tooltip("The hand-made exit trigger that cleared the room; put away once the fog has done it.")]
    [SerializeField] private GameObject exitClearTrigger;

    internal static readonly Color FogGlow = new Color(0.82f, 0.86f, 1f, 1f);
    private bool _built, _passing;
    private Vector3 _start;
    private float _startYaw;

    private void Start()
    {
        if (wallPrefab == null) return;
        int seed = (RunTracker.Instance != null ? RunTracker.Instance.Seed : Random.Range(1, int.MaxValue)) ^ 0x77616c6c; // "wall"
        Build(new System.Random(seed));
    }

    private float CellW => (max.x - min.x) / columns;
    private float CellH => (max.y - min.y) / rows;

    // Wall between two cells: horizontal (along x, between rows) or vertical (along z, between columns).
    private struct Edge
    {
        public Vector2Int A, B;
        public bool Horizontal => A.x == B.x;
    }

    private void Build(System.Random random)
    {
        // Every edge between two cells starts as a wall; a walk through the cells takes down the ones it crosses.
        var walls = new HashSet<(Vector2Int, Vector2Int)>();
        for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
            {
                if (c + 1 < columns) walls.Add((new Vector2Int(c, r), new Vector2Int(c + 1, r)));
                if (r + 1 < rows) walls.Add((new Vector2Int(c, r), new Vector2Int(c, r + 1)));
            }

        var seen = new HashSet<Vector2Int>();
        var stack = new Stack<Vector2Int>();
        var first = new Vector2Int(random.Next(columns), random.Next(rows));
        stack.Push(first);
        seen.Add(first);
        Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (stack.Count > 0)
        {
            Vector2Int at = stack.Peek();
            var next = new List<Vector2Int>();
            foreach (Vector2Int s in steps)
            {
                Vector2Int n = at + s;
                if (n.x >= 0 && n.y >= 0 && n.x < columns && n.y < rows && !seen.Contains(n)) next.Add(n);
            }
            if (next.Count == 0) { stack.Pop(); continue; }
            Vector2Int pick = next[random.Next(next.Count)];
            walls.Remove(Key(at, pick));
            seen.Add(pick);
            stack.Push(pick);
        }

        // Loops, and the gateways clear.
        var standing = new List<(Vector2Int, Vector2Int)>(walls);
        int extra = Mathf.RoundToInt(standing.Count * extraOpenings);
        for (int i = 0; i < extra && standing.Count > 0; i++)
        {
            int k = random.Next(standing.Count);
            walls.Remove(standing[k]);
            standing.RemoveAt(k);
        }
        walls.RemoveWhere(w => NearGateway(w));

        // Out with the old, up with the new.
        foreach (GameObject w in handMadeWalls) if (w != null) w.SetActive(false);
        foreach (GameObject t in handMadeTorches) if (t != null) t.SetActive(false);
        int count = 0;
        foreach ((Vector2Int a, Vector2Int b) in walls)
        {
            Vector3 centre = Middle(a, b);
            bool horizontal = a.x == b.x; // stacked cells: the wall runs along x
            GameObject wall = Instantiate(wallPrefab, centre, Quaternion.Euler(0f, horizontal ? 0f : 90f, 0f), transform);
            wall.name = "Maze Wall " + count;
            ClearProps(centre, horizontal);
            if (torchPrefab != null && torchEvery > 0 && count % torchEvery == 0) HangTorch(centre, horizontal, random);
            count++;
        }
        PlaceFogs(walls, random);
    }

    // ---------------- The ways in and out
    private Vector3 CellCentre(Vector2Int c) => new Vector3(min.x + (c.x + 0.5f) * CellW, wallY, min.y + (c.y + 0.5f) * CellH);

    // A random start, and the exit at the dead end the longest walk away from it (a breadth-first search over the cells
    // the maze joins). The gateways are walled up, so the fogs are the only ways in and out.
    private void PlaceFogs(HashSet<(Vector2Int, Vector2Int)> walls, System.Random random)
    {
        var open = new Dictionary<Vector2Int, List<Vector2Int>>();
        Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
            {
                var at = new Vector2Int(c, r);
                var ways = new List<Vector2Int>();
                foreach (Vector2Int s in steps)
                {
                    Vector2Int n = at + s;
                    if (n.x >= 0 && n.y >= 0 && n.x < columns && n.y < rows && !walls.Contains(Key(at, n))) ways.Add(n);
                }
                open[at] = ways;
            }

        var start = new Vector2Int(random.Next(columns), random.Next(rows));
        var distance = new Dictionary<Vector2Int, int> { [start] = 0 };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Vector2Int at = queue.Dequeue();
            foreach (Vector2Int n in open[at])
                if (!distance.ContainsKey(n)) { distance[n] = distance[at] + 1; queue.Enqueue(n); }
        }
        Vector2Int end = start;
        int far = -1;
        foreach (var kv in distance) // the farthest dead end; the farthest cell if loops left none
        {
            int score = kv.Value + (open[kv.Key].Count == 1 ? 1000 : 0);
            if (score > far) { far = score; end = kv.Key; }
        }

        _start = CellCentre(start);
        _startYaw = open[start].Count > 0 ? Quaternion.LookRotation(CellCentre(open[start][0]) - _start).eulerAngles.y : 0f;
        if (exitFogPrefab != null && end != start && open[end].Count > 0)
        {
            Vector3 toWayIn = CellCentre(open[end][0]) - CellCentre(end); // it faces the way the knight comes
            GameObject fog = Instantiate(exitFogPrefab, CellCentre(end), Quaternion.LookRotation(toWayIn), transform);
            fog.name = "Exit Fog";
            if (fog.TryGetComponent(out FogGate gate)) gate.Bind(this, true);
        }
        foreach (GameObject seal in gatewaySeals) if (seal != null) seal.SetActive(true);
        if (entranceFog != null) entranceFog.Bind(this, false);
        _built = true;
    }

    /// <summary>The knight walked into one of the fogs (FogGate).</summary>
    public void PassFog(bool exit)
    {
        if (_passing || !_built) return;
        PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
        if (player == null) return;
        ChamberData room = spawner != null && chamberIndex < spawner.chambers.Count ? spawner.chambers[chamberIndex] : null;
        bool leave = exit || (room != null && room.isCleared); // a cleared maze: the way in goes straight through
        _passing = true;
        PortalTwist.Play(() =>
        {
            if (leave && exitSpot != null)
            {
                player.TeleportTo(Standing(exitSpot.position), exitSpot.eulerAngles.y);
                if (exit && room != null && !room.isCleared)
                {
                    spawner.ForceClearChamber(chamberIndex);
                    if (exitClearTrigger != null) exitClearTrigger.SetActive(false);
                }
            }
            else if (!leave)
            {
                player.TeleportTo(Standing(_start), _startYaw);
                if (room != null) spawner.OnChamberTriggerEntered(room);
            }
            _passing = false;
        }, FogGlow);
    }

    // Where the player's pivot goes to stand at a point on the floor (it's the middle of his capsule).
    internal static Vector3 Standing(Vector3 floorPoint)
    {
        if (Physics.Raycast(floorPoint + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            floorPoint = hit.point;
        return floorPoint + Vector3.up * 1.05f;
    }

    private static (Vector2Int, Vector2Int) Key(Vector2Int a, Vector2Int b) =>
        a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);

    private Vector3 Middle(Vector2Int a, Vector2Int b) =>
        new Vector3(min.x + (a.x + b.x + 1) * 0.5f * CellW, wallY, min.y + (a.y + b.y + 1) * 0.5f * CellH);

    private bool NearGateway((Vector2Int a, Vector2Int b) w)
    {
        Vector3 m = Middle(w.a, w.b);
        foreach (Vector2 g in keepOpen)
            if (Vector2.Distance(new Vector2(m.x, m.z), g) < Mathf.Max(CellW, CellH) * 0.75f) return true;
        return false;
    }

    // A prop where a wall now stands (within its length, a metre either side) is put away.
    private void ClearProps(Vector3 centre, bool horizontal)
    {
        float half = (horizontal ? CellW : CellH) * 0.5f + 0.3f;
        foreach (GameObject p in props)
        {
            if (p == null || !p.activeSelf) continue;
            Vector3 d = p.transform.position - centre;
            float along = horizontal ? d.x : d.z, across = horizontal ? d.z : d.x;
            if (Mathf.Abs(along) < half && Mathf.Abs(across) < 1.1f) p.SetActive(false);
        }
    }

    private void HangTorch(Vector3 centre, bool horizontal, System.Random random)
    {
        int side = random.Next(2) == 0 ? 1 : -1;
        Vector3 facing = horizontal ? new Vector3(0f, 0f, side) : new Vector3(side, 0f, 0f);
        Vector3 at = new Vector3(centre.x, torchY, centre.z) + facing * 0.5f;
        GameObject torch = Instantiate(torchPrefab, at, Quaternion.LookRotation(facing), transform);
        torch.transform.localScale = torchScale;
    }
}
