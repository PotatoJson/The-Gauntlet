using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The skeleton archer: a marksman. It stands well off and takes its time over each shot: a line from its bow follows
/// the player while it draws, then sets (it follows no longer, and brightens), and a moment later the arrow goes down
/// that line, fast, to the first wall. So the arrow is dodged by moving once the line has set, or by getting something
/// in between while it still follows; and a blow while it draws spoils the shot. After a few shots from one spot it
/// moves to another. Up close it has nothing to do but back away (SupportEnemy: it keeps out of the melee).
/// Its effects are Foe_AimLine / Foe_Arrow / Foe_ArrowHit (GauntletFxBuilder); its clips, animator and prefab are
/// built by EnemyMoveBuilder (Tools > Enemies > Build Skeleton Archer).
/// </summary>
public class ArcherEnemy : SupportEnemy
{
    protected override string HurtEvent => "event:/Foes/Archer_Hurt";
    protected override string DeathEvent => "event:/Foes/Archer_Death";
    private const string DrawSound = "event:/Foes/Archer_Draw", LooseSound = "event:/Foes/Archer_Loose", HitSound = "event:/Foes/Archer_Hit";

    [Header("Shooting")]
    [Tooltip("It shoots from anywhere within this of the player, in sight of them.")]
    [SerializeField] private float shotRange = 26f;
    [Tooltip("With the player nearer than this, it doesn't draw: it gets away.")]
    [SerializeField] private float tooClose = 6f;
    [Tooltip("Seconds the line follows the player, as it draws.")]
    [SerializeField] private float aimSeconds = 1.3f;
    [Tooltip("Seconds the line is set, before the arrow goes: the time there is to get off it.")]
    [SerializeField] private float setSeconds = 0.4f;
    [Tooltip("Seconds from one arrow to drawing the next.")]
    [SerializeField] private Vector2 shotEvery = new Vector2(2.2f, 3.2f);
    [Tooltip("Seconds before it draws again, after a blow spoiled the shot.")]
    [SerializeField] private float spoiledRest = 1.5f;
    [SerializeField] private float arrowSpeed = 45f;
    [Tooltip("How far an arrow goes with nothing in its way.")]
    [SerializeField] private float arrowReach = 40f;
    [Tooltip("How near its line the player has to be to be struck.")]
    [SerializeField] private float arrowRadius = 0.55f;
    [Tooltip("Before the level's own scaling: 18 in the first level, 22 in the second (x1.2), 24 in the third (x1.3).")]
    [SerializeField] private float arrowDamage = 18.33f;
    [SerializeField] private int arrowPoise = 15;

    [Header("Moving on")]
    [Tooltip("Shots from one spot before it finds another.")]
    [SerializeField] private int shotsPerSpot = 3;
    [Tooltip("How far along, across the player's front, the next spot is looked for.")]
    [SerializeField] private Vector2 moveBy = new Vector2(6f, 10f);
    [Tooltip("Degrees its body is turned from the player as it aims: its stance is side-on, the bow arm out to its left, and this is what puts that arm on them.")]
    [SerializeField] private float aimTurn = 70f;
    [Tooltip("Seconds it takes to come round to that as it draws (its clip turns it into the stance over about as long).")]
    [SerializeField] private float turnSeconds = 0.8f;
    [Tooltip("The grip of its bow: where the line and the arrow start.")]
    [SerializeField] private Transform bowPoint;

    private static readonly int AnimAiming = Animator.StringToHash("Aiming");
    private static readonly Color SetColour = new Color(1f, 0.95f, 0.75f, 0.95f);

    private enum Shot { None, Following, Set }
    private Shot _shot;
    private float _phaseEnds, _nextShot, _moveUntil, _drewAt;
    private Vector3 _along;
    private int _shotsHere;
    private Vector3? _moveTo;
    private GameObject _line;
    private LineRenderer _wire;

    /// <summary>Drawing, or its line set (the sandbox panel shows it).</summary>
    public bool Aiming => _shot != Shot.None;

    protected override Transform Busy => _shot != Shot.None ? player : null;
    protected override float BusyTurn => aimTurn * Mathf.Clamp01((Time.time - _drewAt) / Mathf.Max(0.05f, turnSeconds));

    private Vector3 From => bowPoint != null ? bowPoint.position : transform.position + Vector3.up * 1.4f;

    protected override void ContinueCombat()
    {
        if (isStunned || isInHitStun || _shot != Shot.None) return;

        Look();
        if (player == null) { Idle(); return; }
        float far = GetDistanceToPlayer();
        if (far < tooClose) { _moveTo = null; Idle(); return; }
        if (far > shotRange || !HasLineOfSightToPlayer()) { _moveTo = null; Walk(player.position); return; } // to where it has a shot

        if (_moveTo.HasValue)
        {
            bool there = Vector3.ProjectOnPlane(_moveTo.Value - transform.position, Vector3.up).magnitude < 0.8f;
            if (there || Time.time > _moveUntil) { _moveTo = null; _shotsHere = 0; }
            else { Walk(_moveTo.Value); return; }
        }
        if (_shotsHere >= shotsPerSpot && MoveOn()) return;

        if (Time.time >= _nextShot) Draw();
        else Stand();
    }

    // A new spot: along, across the player's front, on floor it can walk straight to and still see them from.
    private bool MoveOn()
    {
        Vector3 to = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up).normalized;
        Vector3 across = Vector3.Cross(Vector3.up, to);
        float way = Random.value < 0.5f ? 1f : -1f;
        for (int tries = 0; tries < 2; tries++, way = -way)
        {
            Vector3 want = transform.position + across * (way * Random.Range(moveBy.x, moveBy.y)) - to * Random.Range(0f, 2f);
            if (!NavMesh.SamplePosition(want, out NavMeshHit floor, 2f, NavMesh.AllAreas)) continue;
            if (NavMesh.Raycast(transform.position, floor.position, out _, NavMesh.AllAreas)) continue;
            if (!Clear(floor.position + Vector3.up * 1.5f, player.position)) continue;
            _moveTo = floor.position;
            _moveUntil = Time.time + 5f;
            Walk(floor.position);
            return true;
        }
        _shotsHere = 0; // nowhere better: it stays where it is
        return false;
    }

    // ---------------- A shot
    private void Draw()
    {
        if (_shot != Shot.None || player == null) return;
        _shot = Shot.Following;
        _drewAt = Time.time;
        _phaseEnds = Time.time + aimSeconds;
        _along = (player.position - From).normalized;
        isAttacking = true; // rooted, and a blow that staggers it clears this
        Stand();
        animator?.SetBool(AnimAiming, true);
        _line = FoeFx.Play("Foe_AimLine", From);
        _wire = _line != null ? _line.GetComponent<LineRenderer>() : null;
        PlaySound(DrawSound);
    }

    protected override void Tick()
    {
        if (_shot == Shot.None) return;
        if (isStunned || isInHitStun || !isAttacking) { End(true); return; }
        Stand();

        if (_shot == Shot.Following)
        {
            if (player == null || !Clear(From, player.position)) { End(false); return; } // they've got something in between
            _along = (player.position - From).normalized;
            if (Time.time >= _phaseEnds)
            {
                _shot = Shot.Set;
                _phaseEnds = Time.time + setSeconds;
                if (_wire != null)
                {
                    _wire.startColor = _wire.endColor = SetColour;
                    _wire.widthMultiplier *= 2.2f;
                }
            }
        }
        else if (Time.time >= _phaseEnds)
        {
            StartCoroutine(Fly(From, _along));
            PlaySound(LooseSound);
            _shotsHere++;
            End(false);
            return;
        }

        if (_wire != null)
        {
            _wire.SetPosition(0, From);
            _wire.SetPosition(1, From + _along * Reach(From, _along, arrowReach));
        }
    }

    private void End(bool spoiled)
    {
        if (_shot == Shot.None) return;
        _shot = Shot.None;
        isAttacking = false;
        animator?.SetBool(AnimAiming, false);
        if (_line != null) Destroy(_line);
        _line = null;
        _wire = null;
        _nextShot = Time.time + (spoiled ? spoiledRest : Random.Range(shotEvery.x, shotEvery.y));
        if (!IsDead() && !isStunned && !isInHitStun && navAgent.isOnNavMesh) navAgent.isStopped = false;
    }

    // The arrow: down the line it was set on, to the first wall. It strikes the player if they're near enough to where it passes.
    private IEnumerator Fly(Vector3 from, Vector3 along)
    {
        float reach = Reach(from, along, arrowReach);
        GameObject arrow = FoeFx.Play("Foe_Arrow", from, Quaternion.LookRotation(along));
        if (arrow != null) Destroy(arrow, reach / arrowSpeed + 1f); // whatever becomes of the archer meanwhile

        bool struck = false;
        for (float gone = 0f; gone < reach && !struck;)
        {
            float next = Mathf.Min(reach, gone + arrowSpeed * Time.deltaTime);
            Vector3 a = from + along * gone, b = from + along * next;
            if (player != null && playerHealth != null && FromSegment(player.position, a, b) <= arrowRadius)
            {
                struck = true;
                playerHealth.TakeDamage(arrowDamage, arrowPoise, gameObject);
                FoeFx.Play("Foe_ArrowHit", player.position);
                FMODUnity.RuntimeManager.PlayOneShot(HitSound, player.position);
            }
            gone = next;
            if (arrow != null) arrow.transform.position = b;
            yield return null;
        }
        if (!struck)
        {
            FoeFx.Play("Foe_ArrowHit", from + along * reach);
            FMODUnity.RuntimeManager.PlayOneShot(HitSound, from + along * reach);
        }
        if (arrow != null) Destroy(arrow, 0.15f); // its trail catches up first
    }

    private static float FromSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float along = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(point, a + ab * along);
    }

    // A blow spoils the shot whether or not it staggers the archer.
    public override void TakeDamage(float damage)
    {
        bool blow = _shot != Shot.None && !IsDotTick;
        base.TakeDamage(damage);
        if (blow) End(true);
    }

    protected override void Die()
    {
        End(true);
        base.Die();
    }

    private void OnDisable() => End(true);
}
