using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// What the enemies that never fight for themselves have in common (the priest, the summoner): they take no turn among
/// the melee enemies, are in the fight as soon as they know of the player, keep near the others and off the player,
/// and face what they're busy with rather than always the player.
/// </summary>
public abstract class SupportEnemy : BaseEnemy
{
    // They keep their own distance and have no swing to take a turn with.
    protected override bool UsesAttackTokens => false;

    [Header("Keeping away")]
    [Tooltip("Nearer the player than this, it backs off.")]
    [SerializeField] private float keepFromPlayer = 8f;
    [SerializeField] private float backSpeed = 2.2f;
    [Tooltip("It follows the others when the nearest of them is further off than this.")]
    [SerializeField] private float keepWithin = 9.5f;

    private static readonly int AnimBacking = Animator.StringToHash("Backing");

    private Quaternion _facing;
    private bool _backing;
    private float _nextLook;

    /// <summary>The other enemies about it (never a bomb rat), as last looked: a couple of times a second, so one of
    /// them may have died since. <see cref="Living"/> says.</summary>
    protected readonly List<BaseEnemy> Others = new List<BaseEnemy>();
    protected BaseEnemy Nearest { get; private set; }

    /// <summary>What it's turned to face while it's busy with it. Null: the way it's walking, or the player.</summary>
    protected virtual Transform Busy => null;

    /// <summary>Degrees it stands turned from facing that, for a stance that is side-on to it (an archer's).</summary>
    protected virtual float BusyTurn => 0f;

    protected static bool Living(BaseEnemy other) => other != null && other.gameObject.activeInHierarchy && !other.IsDead();

    protected override void Start()
    {
        base.Start();
        hasOpenedWithCharge = true; // there's no opening charge for it to make
        _facing = transform.rotation;
    }

    public override void LightAttack() { }
    public override void HeavyAttack() { }
    public override void ChargeAttack() { }

    // In the fight as soon as it knows of the player: it has no need to close with them first.
    protected override void CheckEngagement()
    {
        isEngaged = true;
        hasOpenedWithCharge = true;
    }

    protected override void Update()
    {
        base.Update();
        if (IsDead()) return;

        Tick();
        Turn();
        animator?.SetBool(AnimBacking, _backing && navAgent.velocity.sqrMagnitude > 0.04f);
    }

    /// <summary>Every frame it's alive, after the base has had its say: for what must go on, or be broken off, while
    /// it stands rooted or reels (when the base's own thinking doesn't reach ContinueCombat).</summary>
    protected virtual void Tick() { }

    protected void Look()
    {
        if (Time.time < _nextLook)
        {
            if (!Living(Nearest)) Nearest = null;
            return;
        }
        _nextLook = Time.time + 0.4f;

        Others.Clear();
        Nearest = null;
        float nearest = float.MaxValue;
        foreach (BaseEnemy other in FindObjectsByType<BaseEnemy>(FindObjectsSortMode.None))
        {
            if (other == this || other is BombRat || !Living(other)) continue;
            float apart = Vector3.Distance(transform.position, other.transform.position);
            if (apart > awarenessRange) continue;
            Others.Add(other);
            if (apart < nearest) { nearest = apart; Nearest = other; }
        }
    }

    /// <summary>With nothing to do: off the player first, then back among the others if they've left it behind, else stood.</summary>
    protected void Idle()
    {
        if (player != null && GetDistanceToPlayer() < keepFromPlayer && BackOff()) return;
        if (Nearest != null && Vector3.Distance(transform.position, Nearest.transform.position) > keepWithin) Walk(Nearest.transform.position);
        else Stand();
    }

    protected void Walk(Vector3 to) => Go(to, chaseSpeed, false);

    protected void Stand()
    {
        _backing = false;
        if (!navAgent.isOnNavMesh) return;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        navAgent.ResetPath();
    }

    private void Go(Vector3 to, float speed, bool backing)
    {
        _backing = backing;
        if (!navAgent.isOnNavMesh) return;
        navAgent.isStopped = false;
        navAgent.speed = speed;
        if (Vector3.SqrMagnitude(navAgent.destination - to) > 1f) navAgent.SetDestination(to);
    }

    // Straight back from the player, facing them, for as long as there's floor behind it. False when there isn't.
    private bool BackOff()
    {
        Vector3 away = Vector3.ProjectOnPlane(transform.position - player.position, Vector3.up).normalized;
        if (!navAgent.isOnNavMesh || away == Vector3.zero) return false;
        if (!NavMesh.SamplePosition(transform.position + away * 3f, out NavMeshHit floor, 1.5f, NavMesh.AllAreas)) return false;
        if (NavMesh.Raycast(transform.position, floor.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < 1f) return false;
        Go(floor.position, backSpeed, true);
        return true;
    }

    // Which way it faces is its own to say (the base would have it always on the player): at what it's busy with, at
    // the player when it stands or backs off, and the way it's going when it walks.
    private void Turn()
    {
        if (!isAware || isStunned || isInHitStun) { _facing = transform.rotation; return; }

        Transform busy = Busy;
        Vector3 look = busy != null ? busy.position - transform.position
            : !_backing && navAgent.velocity.sqrMagnitude > 0.05f ? navAgent.velocity
            : player != null ? player.position - transform.position
            : transform.forward;
        look.y = 0f;
        if (look.sqrMagnitude > 0.001f)
        {
            Quaternion want = Quaternion.LookRotation(look);
            if (busy != null) want *= Quaternion.Euler(0f, BusyTurn, 0f);
            _facing = Quaternion.RotateTowards(_facing, want, 420f * Time.deltaTime);
        }
        transform.rotation = _facing;
    }
}
