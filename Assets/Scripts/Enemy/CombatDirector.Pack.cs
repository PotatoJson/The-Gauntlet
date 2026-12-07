using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The moves two enemies make together (BaseEnemy.Pack has the moves): every so often the director looks for a pair
/// that's free and placed for one, and steps it through. One at a time. It's stepped from here so that either of the two
/// dying, or the move giving up, always lets the other go and clears what it put on the floor.
/// </summary>
public partial class CombatDirector
{
    [Header("Moves made together")]
    [Tooltip("Off: enemies only ever attack one by one.")]
    [SerializeField] private bool packMoves = true;
    [Tooltip("Seconds from one such move to the next being looked for.")]
    [SerializeField] private Vector2 packEverySeconds = new Vector2(9f, 15f);
    [Tooltip("Only enemies within this of the player are picked.")]
    [SerializeField] private float packRange = 14f;

    private const float CallSeconds = 3.5f; // the longest the two are given to finish their swings (the longest of those is under three)
    private float _nextPack = 6f;
    private bool _packRunning;
    private readonly List<BaseEnemy> _near = new List<BaseEnemy>();
    private readonly List<(System.Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator> move, BaseEnemy a, BaseEnemy b)> _pairs
        = new List<(System.Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator>, BaseEnemy, BaseEnemy)>();

    private void TickPack()
    {
        if (!packMoves || _packRunning || _player == null || Time.time < _nextPack || _playerDodging) return;

        _near.Clear();
        foreach (var pair in _members)
            if (pair.Key != null && pair.Key.PackAble && DistanceToPlayer(pair.Key) <= packRange) _near.Add(pair.Key);
        if (_near.Count < 2) return;

        // One pair for each move that has one, from a random place in the list so it isn't always the same two.
        _pairs.Clear();
        int start = Random.Range(0, _near.Count);
        Find(BaseEnemy.PackLaunch, start, (a, b) => Brawler(a) && a.SeesPlayer
            && (b is BasicEnemy || b.Pack == BaseEnemy.PackKind.Small) && b.PackSoon && Apart(a, b) < 7f);
        Find(BaseEnemy.PackPincer, start, (a, b) => Brawler(a) && a is EliteEnemy && Brawler(b) && DistanceToPlayer(a) < 10f && DistanceToPlayer(b) < 10f);
        Find(BaseEnemy.PackBowl, start, (a, b) => Brawler(a) && b.Pack == BaseEnemy.PackKind.Spinner && b.PackSoon && b.SeesPlayer && Apart(a, b) < 8f);
        Find(BaseEnemy.PackFirebrand, start, (a, b) => a.Pack == BaseEnemy.PackKind.Caster && Brawler(b) && b.SeesPlayer && Apart(a, b) < 12f);
        Find(BaseEnemy.PackCrossfire, start, (a, b) => a.Pack == BaseEnemy.PackKind.Shooter && b.Pack == BaseEnemy.PackKind.Shooter && a.SeesPlayer && b.SeesPlayer);
        if (_pairs.Count == 0) return;

        var chosen = _pairs[Random.Range(0, _pairs.Count)];
        StartCoroutine(RunPack(chosen.move, chosen.a, chosen.b));
    }

    private static bool Brawler(BaseEnemy enemy) => enemy.Pack == BaseEnemy.PackKind.Brawler && enemy.PackSoon;
    private static bool Held(BaseEnemy enemy) => enemy.Pack != BaseEnemy.PackKind.Caster && enemy.Pack != BaseEnemy.PackKind.Shooter;
    private static float Apart(BaseEnemy a, BaseEnemy b) => Vector3.Distance(a.transform.position, b.transform.position);

    private void Find(System.Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator> move, int start, System.Func<BaseEnemy, BaseEnemy, bool> fits)
    {
        for (int i = 0; i < _near.Count; i++)
            for (int j = 0; j < _near.Count; j++)
            {
                BaseEnemy a = _near[(start + i) % _near.Count], b = _near[(start + j) % _near.Count];
                if (a == b || !fits(a, b)) continue;
                _pairs.Add((move, a, b));
                return;
            }
    }

    private IEnumerator RunPack(System.Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator> move, BaseEnemy a, BaseEnemy b)
    {
        _packRunning = true;

        // The two it holds finish the swings they're in, and start no new ones, before it begins (a caster or an eye
        // isn't held: it carries on). If that takes too long, it's dropped and looked for again shortly.
        bool holdA = Held(a), holdB = Held(b);
        a.PackCalled = holdA;
        b.PackCalled = holdB;
        for (float waited = 0f; a != null && b != null && ((holdA && !a.FreeForPack) || (holdB && !b.FreeForPack)); waited += Time.deltaTime)
        {
            if (waited > CallSeconds || !a.PackAble || !b.PackAble) break;
            yield return null;
        }
        if (a != null) a.PackCalled = false;
        if (b != null) b.PackCalled = false;
        if (a == null || b == null || (holdA && !a.FreeForPack) || (holdB && !b.FreeForPack))
        {
            _nextPack = Time.time + 2f;
            _packRunning = false;
            yield break;
        }

        float began = Time.time;
        var fx = new List<GameObject>();
        IEnumerator steps = move(a, b, fx);
        while (true)
        {
            bool more;
            try { more = steps.MoveNext(); }
            catch (System.Exception e) { Debug.LogException(e); more = false; } // a move that trips must still let its two go
            if (!more) break;
            yield return steps.Current;
        }

        // Whatever happened, the two are let go and the floor's cleared: nothing here may stop the next move being made.
        foreach (BaseEnemy one in new[] { a, b })
        {
            try { if (one != null) one.PackEnd(); }
            catch (System.Exception e) { Debug.LogException(e); }
        }
        foreach (GameObject left in fx) if (left != null) Destroy(left);
        // One dropped before it began (no room for it) is looked for again soon; one that was made, after the usual while.
        _nextPack = Time.time + (Time.time - began < 0.5f ? 2f : Random.Range(packEverySeconds.x, packEverySeconds.y));
        _packRunning = false;
    }
}
