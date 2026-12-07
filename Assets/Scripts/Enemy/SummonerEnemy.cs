using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The summoner: a pit-demon with a burning cage of vermin on its back. It never attacks. Every few seconds, while it
/// can see the player, it stands and calls a bomb rat out onto the floor in front of it (BombRat), up to a few at once.
/// It is rooted while it calls, and a blow in that time breaks the call. When it dies, its rats' fuses go out.
/// Between calls it keeps near the others and off the player (SupportEnemy).
/// Its effects are Foe_Summon / Foe_CageFire (GauntletFxBuilder); its clips, animator and prefab are built by
/// EnemyMoveBuilder (Tools > Enemies > Build Summoner And Rat).
/// </summary>
public class SummonerEnemy : SupportEnemy
{
    protected override string HurtEvent => "event:/Foes/Summoner_Hurt";
    protected override string DeathEvent => "event:/Foes/Summoner_Death";
    private const string CallSound = "event:/Foes/Summoner_Call";

    [Header("Summoning")]
    [SerializeField] private BombRat ratPrefab;
    [Tooltip("The most of its rats alive at once.")]
    [SerializeField] private int maxRats = 3;
    [Tooltip("Seconds from one rat coming out to the next call.")]
    [SerializeField] private Vector2 summonEvery = new Vector2(6f, 8f);
    [Tooltip("Seconds it stands calling before the rat is out.")]
    [SerializeField] private float callSeconds = 1.1f;
    [Tooltip("Seconds before it can call again, after a blow broke the call.")]
    [SerializeField] private float brokenRest = 2.5f;
    [Tooltip("It only calls with the player within this, and in sight.")]
    [SerializeField] private float callRange = 22f;
    [Tooltip("How far in front of it the rat comes out.")]
    [SerializeField] private float outAhead = 1.8f;
    [Tooltip("The cage on its back: where its fire burns.")]
    [SerializeField] private Transform cage;

    private static readonly int AnimCalling = Animator.StringToHash("Calling");

    private readonly List<BombRat> _rats = new List<BombRat>();
    private float _nextCall, _outAt;
    private bool _calling;
    private Vector3 _spot;
    private GameObject _fire;

    /// <summary>How many of its rats are alive.</summary>
    public int Rats { get { Tidy(); return _rats.Count; } }

    protected override Transform Busy => _calling ? player : null;

    protected override void Start()
    {
        base.Start();
        _nextCall = Time.time + 1.5f;
        if (cage != null) _fire = FoeFx.Play("Foe_CageFire", cage.position, cage);
    }

    protected override void Tick()
    {
        if (!_calling) return;
        if (isStunned || isInHitStun || !isAttacking) { End(true); return; }
        Stand();
        if (Time.time >= _outAt)
        {
            Release();
            End(false);
        }
    }

    protected override void ContinueCombat()
    {
        if (isStunned || isInHitStun || _calling) return;

        Look();
        Tidy();
        if (Time.time >= _nextCall && _rats.Count < maxRats && player != null && GetDistanceToPlayer() <= callRange && HasLineOfSightToPlayer()) Call();
        else Idle();
    }

    private void Tidy()
    {
        for (int i = _rats.Count - 1; i >= 0; i--)
            if (_rats[i] == null || _rats[i].IsDead()) _rats.RemoveAt(i);
    }

    // It stands and calls: the floor in front of it marked where the rat will come out.
    private void Call()
    {
        if (ratPrefab == null || _calling) return;
        Vector3 ahead = player != null ? Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up).normalized : transform.forward;
        Vector3 spot = transform.position + ahead * outAhead;
        if (!NavMesh.SamplePosition(spot, out NavMeshHit floor, 2f, NavMesh.AllAreas)) return; // nowhere to put one down
        _spot = floor.position;

        _calling = true;
        _outAt = Time.time + callSeconds;
        isAttacking = true; // rooted, and a blow that staggers it clears this
        Stand();
        animator?.SetBool(AnimCalling, true);
        FoeFx.Play("Foe_Summon", _spot);
        PlaySound(CallSound);
    }

    private void Release()
    {
        Vector3 to = player != null ? Vector3.ProjectOnPlane(player.position - _spot, Vector3.up) : transform.forward;
        BombRat rat = Instantiate(ratPrefab, _spot, to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to) : transform.rotation);
        rat.ScaleForLevel(1f, DamageScale); // its blast is as hard as the level makes this one's blows
        _rats.Add(rat);
        FoeFx.Play("Foe_RatOut", _spot);
    }

    private void End(bool broken)
    {
        if (!_calling) return;
        _calling = false;
        isAttacking = false;
        animator?.SetBool(AnimCalling, false);
        _nextCall = Time.time + (broken ? brokenRest : Random.Range(summonEvery.x, summonEvery.y));
        if (!IsDead() && !isStunned && !isInHitStun && navAgent.isOnNavMesh) navAgent.isStopped = false;
    }

    // A blow breaks the call whether or not it staggers the summoner.
    public override void TakeDamage(float damage)
    {
        bool blow = _calling && !IsDotTick;
        base.TakeDamage(damage);
        if (blow) End(true);
    }

    protected override void Die()
    {
        End(true);
        foreach (BombRat rat in _rats)
            if (rat != null) rat.Fizzle();
        _rats.Clear();
        FoeFx.Fade(_fire);
        base.Die();
    }
}
