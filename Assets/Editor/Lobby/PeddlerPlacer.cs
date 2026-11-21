using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Puts the peddler in each level, with every spot he might set up at this run (he picks one by the run's seed, see
/// <see cref="ShopInteractable"/>): flat, clear ground anywhere the knight can walk to, spread over the whole level.
/// Not in a boss arena, not on a hazard, not in a doorway or on top of a reward, chest or shrine; and in the first
/// level, not in the first chamber. Re-running rebuilds him and his spots. Tools > Lobby > Place Peddlers.
/// </summary>
public static class PeddlerPlacer
{
    private static readonly string[] Levels = { "Dungeon Level", "Cave Level", "Hell Level" };
    private const int MaxSpots = 24;
    private const float Spread = 14f;   // metres between spots, at least

    [MenuItem("Tools/Lobby/Place Peddlers")]
    public static void PlaceAll()
    {
        foreach (string level in Levels)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/Scenes/{level}.unity");
            string what = Place(level == MetaFlow.FirstLevel);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Peddler] {level}: {what}");
        }
    }

    /// <summary>Builds him and his spots in the open scene; returns how it went.</summary>
    public static string Place(bool firstLevel)
    {
        foreach (ShopInteractable old in Object.FindObjectsByType<ShopInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);

        GameObject spawn = GameObject.Find("PlayerSpawn");
        if (spawn == null) return "no PlayerSpawn";

        // A level with the player standing in it would have him in the way of every ray.
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) player.transform.root.gameObject.SetActive(false);
        try
        {
            List<(Vector3 at, float yaw)> spots = FindSpots(spawn.transform.position, firstLevel);
            if (spots.Count == 0) return "no spot found";
            Build(spots);
            return $"{spots.Count} spots";
        }
        finally
        {
            if (player != null) player.transform.root.gameObject.SetActive(true);
        }
    }

    private static List<(Vector3, float)> FindSpots(Vector3 spawn, bool firstLevel)
    {
        Physics.SyncTransforms();
        NavMesh.SamplePosition(spawn, out NavMeshHit start, 6f, NavMesh.AllAreas);

        // what's off limits
        var avoid = new List<Vector3> { spawn };
        foreach (var t in Object.FindObjectsByType<ChamberRewardTrigger>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        foreach (var t in Object.FindObjectsByType<GauntletInteractable>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        foreach (var t in Object.FindObjectsByType<ShrineInteractable>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        foreach (var t in Object.FindObjectsByType<LevelTransition>(FindObjectsInactive.Include, FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        var bossArenas = new List<Bounds>();
        // Where each chamber's enemies stand: a spot the knight can reach is one these can walk to (the level's
        // NavMesh is cut at every door, so "reachable from the spawn" only covers the first room).
        var anchors = new List<(Vector3 at, bool first)>();
        if (!firstLevel) anchors.Add((start.position, false));
        foreach (EnemySpawner spawner in Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
        {
            List<ChamberData> chambers = spawner.chambers;
            for (int i = 0; i < chambers.Count; i++)
            {
                ChamberData c = chambers[i];
                bool boss = c.bossSpawns != null && c.bossSpawns.Count > 0;
                foreach (Animator door in c.chamberDoorAnimators) if (door != null) avoid.Add(door.transform.position);
                foreach (Collider trigger in c.chamberTriggers)
                {
                    if (trigger == null) continue;
                    avoid.Add(trigger.bounds.center);
                    if (boss)
                    {
                        Bounds arena = trigger.bounds;
                        arena.Expand(new Vector3(36f, 30f, 36f));
                        bossArenas.Add(arena);
                    }
                }
                foreach (BossSpawnPoint b in c.bossSpawns)
                    if (b.spawnPoint != null) bossArenas.Add(new Bounds(b.spawnPoint.position, new Vector3(70f, 60f, 70f)));
                if (boss) continue;
                foreach (Transform group in new[] { c.gruntSpawnPoints, c.eliteSpawnPoints, c.peeperSpawnPoints, c.casterSpawnPoints, c.shieldSpawnPoints, c.spinningSpawnPoints, c.biterSpawnPoints })
                {
                    if (group == null) continue;
                    foreach (Transform point in group.childCount > 0 ? (IEnumerable<Transform>)group.Cast<Transform>() : new[] { group })
                        if (NavMesh.SamplePosition(point.position, out NavMeshHit on, 4f, NavMesh.AllAreas))
                            anchors.Add((on.position, firstLevel && i == 0)); // the first level's first chamber is off limits
                }
            }
        }

        NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
        var areas = new float[mesh.indices.Length / 3];
        float total = 0f;
        for (int t = 0; t < areas.Length; t++)
        {
            Vector3 a = mesh.vertices[mesh.indices[t * 3]], b = mesh.vertices[mesh.indices[t * 3 + 1]], c = mesh.vertices[mesh.indices[t * 3 + 2]];
            total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            areas[t] = total;
        }

        var rng = new System.Random(1234);
        var found = new List<(Vector3 at, float yaw)>();
        for (int n = 0; n < 4000 && found.Count < 200; n++)
        {
            // a point on the walkable ground, every square metre as likely as any other
            float pick = (float)rng.NextDouble() * total;
            int tri = System.Array.BinarySearch(areas, pick);
            if (tri < 0) tri = ~tri;
            tri = Mathf.Min(tri, areas.Length - 1);
            float r1 = Mathf.Sqrt((float)rng.NextDouble()), r2 = (float)rng.NextDouble();
            Vector3 p = (1 - r1) * mesh.vertices[mesh.indices[tri * 3]] + r1 * (1 - r2) * mesh.vertices[mesh.indices[tri * 3 + 1]] + r1 * r2 * mesh.vertices[mesh.indices[tri * 3 + 2]];

            if (bossArenas.Exists(arena => arena.Contains(p))) continue;
            if (avoid.Exists(o => Vector3.Distance(o, p) < 5f)) continue;

            // Which room is it in: the nearest enemy positions it can walk to. None: an island nobody reaches.
            if (firstLevel && Reaches(p, start.position)) continue; // the first room, around the spawn
            anchors.Sort((x, y) => (x.at - p).sqrMagnitude.CompareTo((y.at - p).sqrMagnitude));
            int room = -1;
            for (int a = 0; a < Mathf.Min(8, anchors.Count) && room < 0; a++) if (Reaches(p, anchors[a].at)) room = a;
            if (room < 0 || anchors[room].first) continue;

            // He faces into the room (his front is -z).
            Vector3 dir = p - anchors[room].at;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            float yaw = Quaternion.LookRotation(dir.normalized).eulerAngles.y;

            if (!Fits(p, yaw, out Vector3 ground)) continue;
            found.Add((ground, yaw));
        }

        // Spread out: each spot the furthest from those already kept.
        var kept = new List<(Vector3 at, float yaw)>();
        if (found.Count > 0) kept.Add(found[0]);
        while (kept.Count < MaxSpots)
        {
            float bestDist = -1f;
            int best = -1;
            for (int i = 0; i < found.Count; i++)
            {
                float d = float.MaxValue;
                foreach (var k in kept) d = Mathf.Min(d, Vector3.Distance(k.at, found[i].at));
                if (d > bestDist) { bestDist = d; best = i; }
            }
            if (best < 0 || bestDist < Spread) break;
            kept.Add(found[best]);
        }
        return kept;
    }

    // Flat, clear ground for him and his rug, and no hazard under or around him.
    private static bool Fits(Vector3 p, float yaw, out Vector3 ground)
    {
        ground = p;
        if (!Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit g, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (g.normal.y < 0.93f) return false;
        ground = g.point;
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        if (Physics.CheckBox(g.point + Vector3.up * 1.45f, new Vector3(1.5f, 1.3f, 1.2f), rot, ~0, QueryTriggerInteraction.Ignore)) return false;
        foreach (Collider c in Physics.OverlapBox(g.point + Vector3.up, new Vector3(2.5f, 2f, 2.5f), rot, ~0, QueryTriggerInteraction.Collide))
            if (c.GetComponent<LavaPool>() || c.GetComponent<DeathZone>() || c.GetComponentInParent<SpikeController>()) return false;
        foreach (Vector3 corner in new[] { new Vector3(1.2f, 0, 0.8f), new Vector3(-1.2f, 0, 0.8f), new Vector3(1.2f, 0, -0.8f), new Vector3(-1.2f, 0, -0.8f) })
        {
            Vector3 cp = g.point + rot * corner;
            if (!Physics.Raycast(cp + Vector3.up, Vector3.down, out RaycastHit ch, 2f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(ch.point.y - g.point.y) > 0.15f) return false;
        }
        return true;
    }

    private static bool Reaches(Vector3 from, Vector3 to)
    {
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    private static void Build(List<(Vector3 at, float yaw)> spots)
    {
        var root = new GameObject("Peddler");
        root.transform.SetPositionAndRotation(spots[0].at, Quaternion.Euler(0f, spots[0].yaw, 0f));
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LobbyProps.PrefabDir + "/Peddler.prefab"), root.transform);
        model.name = "Peddler Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        var light = new GameObject("Lantern Light").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = new Vector3(-0.94f, 2.0f, -0.25f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.65f, 0.3f);
        light.intensity = 3f;
        light.range = 6f;

        var shop = root.AddComponent<ShopInteractable>();
        var so = new SerializedObject(shop);
        so.FindProperty("promptPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/InteractionPrompt.prefab");
        so.ApplyModifiedPropertiesWithoutUndo();
        shop.SetSpots(spots.ConvertAll(s => s.at).ToArray(), spots.ConvertAll(s => s.yaw).ToArray());
        EditorUtility.SetDirty(shop);
    }
}
