using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The moves two enemies make together. The CombatDirector picks the pair and steps the move (so one of them dying
/// can't strand the other); what each does in it is here, where both can be reached into. Every one is called by a
/// glint over both heads, shows on the floor where it will land before it does, and is broken by staggering either
/// of the two before it's let go.
///   Launch     a brawler throws a grunt or a biter onto the player (a shield kneels for it to spring from instead).
///   Pincer     an elite and another brawler get either side of the player and cross through them.
///   Bowl       a brawler kicks a spinner down a lane at the player.
///   Firebrand  a caster lights a ball of fire in a brawler's hand, which lobs it.
///   Crossfire  two eyes fire by turns (neither is held for it: they go on as they were between shots).
/// The brawlers' own moves in them (Pack_*) are built by the editor's EnemyMoveBuilder, the effects (Foe_*) by
/// GauntletFxBuilder.
/// </summary>
public abstract partial class BaseEnemy
{
    public enum PackKind { None, Brawler, Small, Shooter, Caster, Spinner }

    /// <summary>What it can be in a move made with another.</summary>
    public PackKind Pack =>
        this is BasicEnemy || this is EliteEnemy || this is ShieldEnemy ? (UsesAttackTokens ? PackKind.Brawler : PackKind.None)
        : this is BiterEnemy ? PackKind.Small
        : this is EyeEnemy ? PackKind.Shooter
        : this is CasterEnemy ? PackKind.Caster
        : this is SpinningEnemy ? PackKind.Spinner
        : PackKind.None;

    /// <summary>In a move with another: its own thinking waits.</summary>
    public bool InPackMove { get; private set; }

    /// <summary>Up and fighting (a caster or an eye lends itself to a move without stopping what it's at).</summary>
    public bool PackAble => this != null && gameObject.activeInHierarchy && !IsDead() && isAware && isEngaged && !isStunned && !isInHitStun;
    /// <summary>...and able to be in one, once it has finished the swing it's in.</summary>
    public bool PackSoon => PackAble && PackFit && !isCharging && !Evading && !InPackMove && navAgent.isOnNavMesh;
    /// <summary>...and able to now.</summary>
    public bool FreeForPack => PackSoon && !isAttacking;
    /// <summary>Called for a move (the CombatDirector sets it, for a moment): it finishes what it's at and starts no new attack.</summary>
    [System.NonSerialized] public bool PackCalled;
    public bool SeesPlayer => player != null && HasLineOfSightToPlayer();

    /// <summary>False while something of its own rules it out (a shield enemy with its shield broken).</summary>
    protected virtual bool PackFit => true;

    private bool PackHolds => PackAble && InPackMove;
    private static bool Broken(BaseEnemy a, BaseEnemy b) => !a.PackHolds || !b.PackHolds;

    [Header("Moves with another")]
    [Tooltip("Launch: how far round where it lands the thrown one hits, the height of its arc, and its damage as a share of its heavy attack (a biter's: of its bite).")]
    [SerializeField] private float launchRadius = 2.2f;
    [SerializeField] private float launchArc = 2.6f;
    [SerializeField] private float launchDamage = 1.2f;
    [Tooltip("Pincer: how far to each side of the player the two stand, how wide the lane they cross is, and the hit as a share of their two heavy attacks together.")]
    [SerializeField] private float pincerReach = 4.5f;
    [SerializeField] private float pincerWidth = 1.7f;
    [SerializeField] private float pincerDamage = 0.75f;
    [Tooltip("Bowl: how far and how fast a kicked spinner goes...")]
    [SerializeField] private float bowlLength = 12f;
    [SerializeField] private float bowlSpeed = 16f;
    [Tooltip("...and what it does to the player it goes through, as a share of the spinner's heavy attack.")]
    [SerializeField] private float bowlDamage = 1f;
    [Tooltip("Firebrand: how far round where it lands the fire hits, and its damage as a share of the thrower's heavy attack.")]
    [SerializeField] private float fireRadius = 2.4f;
    [SerializeField] private float fireDamage = 1.1f;

    // How long each beat is.
    private const float GatherSeconds = 1.6f;        // the longest one may take getting to its place, before the move's dropped
    private const float LiftSeconds = 0.45f, FlightSeconds = 0.75f, LandSeconds = 0.9f;
    private const float CoilSeconds = 0.5f, CrossSeconds = 0.25f, CrossRest = 0.5f;
    private const float KickSeconds = 0.38f, DizzySeconds = 0.8f;
    private const float KindleSeconds = 0.9f, ThrowAt = 0.47f, LobSeconds = 0.7f;
    private const float CrossfireGap = 0.55f;
    private const int CrossfireShots = 4;

    // Their own sounds (the caster kindling the fire is its own spell-cast).
    private const string CallSound = "event:/Foes/Sync_Call", ThrowSound = "event:/Foes/Sync_Throw", LandSound = "event:/Foes/Sync_Land",
        CrossSound = "event:/Foes/Sync_Cross", BlastSound = "event:/Foes/Sync_Blast", KindleSound = "event:/Foes/Caster_Spell";

    private static readonly int PackThrow = Animator.StringToHash("Pack_Throw"), PackBrace = Animator.StringToHash("Pack_Brace"),
        PackLeap = Animator.StringToHash("Pack_Leap"), PackLand = Animator.StringToHash("Pack_Land"),
        PackLunge = Animator.StringToHash("Pack_Lunge"), PackKick = Animator.StringToHash("Pack_Kick");

    private int _packFrom;

    #region What each of the two does
    private void PackBegin()
    {
        InPackMove = true;
        StopIdleWander(false);
        _packFrom = animator != null ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash : 0;
        PackStill();
    }

    /// <summary>Lets it go, back to its own fight (the CombatDirector calls it when the move's over, however it ended).</summary>
    public void PackEnd()
    {
        if (!InPackMove) return;
        InPackMove = false;
        if (this == null || IsDead()) return;

        (this as SpinningEnemy)?.DisableAxeHitbox();
        isAttacking = false;
        attackCooldownTimer = Mathf.Max(attackCooldownTimer, attackCooldown);
        CombatDirector.Current?.NotifyAttackEnded(this);
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // a thrown one tumbles
        if (animator != null && _packFrom != 0 && (animator.GetCurrentAnimatorStateInfo(0).IsTag("Pack") || animator.GetNextAnimatorStateInfo(0).IsTag("Pack")))
            animator.CrossFadeInFixedTime(_packFrom, 0.15f, 0);
        if (isInHitStun || !navAgent.isOnNavMesh) return; // reeling: that sees it to the floor itself

        navAgent.nextPosition = transform.position;
        transform.position = navAgent.nextPosition;
        navAgent.updatePosition = true;
        navAgent.speed = chaseSpeed * _currentSpeedMultiplier;
        navAgent.isStopped = isStunned;
    }

    private void PackStill()
    {
        if (!navAgent.isOnNavMesh) return;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
    }

    // Sent somewhere on its own feet.
    private void PackRun(Vector3 to, float speed)
    {
        if (!navAgent.isOnNavMesh) return;
        navAgent.isStopped = false;
        navAgent.speed = speed * _currentSpeedMultiplier;
        navAgent.SetDestination(to);
    }

    // Put where the move has it, off the floor if need be: as with an attack, the agent only keeps under it.
    private void PackPlace(Vector3 at)
    {
        isAttacking = true;
        navAgent.updatePosition = false;
        navAgent.nextPosition = at;
        transform.position = at;
    }

    // Moved along the floor, as far as the floor goes. False if it went nowhere (a wall, an edge).
    private bool PackSlide(Vector3 by)
    {
        isAttacking = true;
        navAgent.updatePosition = false;
        Vector3 from = transform.position;
        navAgent.nextPosition = from + by;
        transform.position = navAgent.nextPosition;
        return Flat(transform.position - from).sqrMagnitude > by.sqrMagnitude * 0.1f;
    }

    private void PackFace(Vector3 at)
    {
        Vector3 to = Flat(at - transform.position);
        if (to.sqrMagnitude > 0.001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * Time.deltaTime);
    }

    private void PackPlay(int state, float blend = 0.08f)
    {
        if (animator != null && animator.HasState(0, state)) animator.CrossFadeInFixedTime(state, blend, 0, 0f);
    }

    private void PackHit(float damage, int poise)
    {
        if (playerHealth == null) return;
        playerHealth.TakeDamage(damage, poise, gameObject);
        playerManager?.SetInCombat();
    }

    private Vector3 Hand
    {
        get
        {
            Transform hand = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            return hand != null ? hand.position : Crown;
        }
    }

    private static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
    private static Vector3 Floor(Vector3 at) => NavMesh.SamplePosition(at, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ? hit.position : at;
    private static float Ease(float k) => k * k * (3f - 2f * k);

    // The call: a glint over each of the two, and one of them giving voice.
    private static void Call(BaseEnemy a, BaseEnemy b)
    {
        FoeFx.Play("Foe_Sync", a.Crown + Vector3.up * 0.4f, a.transform);
        FoeFx.Play("Foe_Sync", b.Crown + Vector3.up * 0.4f, b.transform);
        a.PlaySound(CallSound);
    }

    // The floor marked where something will come down, closing in over as long as that is (it is built to take a second).
    private static GameObject Mark(Vector3 at, float radius, float seconds)
    {
        GameObject mark = FoeFx.Play("Foe_Mark", at, scale: radius);
        if (mark == null) return null;
        foreach (ParticleSystem system in mark.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = system.main;
            main.simulationSpeed = 1f / seconds;
        }
        return mark;
    }

    // A lane on the floor, from there to there.
    private static GameObject Lane(Vector3 from, Vector3 to, float width)
    {
        Vector3 along = Flat(to - from);
        GameObject lane = FoeFx.Play("Foe_Lane", (from + to) / 2f, Quaternion.LookRotation(along));
        if (lane != null) lane.transform.localScale = new Vector3(width, 1f, along.magnitude);
        return lane;
    }

    // A thread from there to there.
    private static void Stretch(GameObject thread, Vector3 from, Vector3 to)
    {
        LineRenderer line = thread != null ? thread.GetComponent<LineRenderer>() : null;
        if (line == null) return;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
    }

    private bool PlayerWithin(Vector3 of, float radius) =>
        player != null && Flat(player.position - of).magnitude <= radius && Mathf.Abs(player.position.y - of.y) < 2f;
    #endregion

    #region Launch
    /// <summary>The carrier throws the flyer onto the player (a shield kneels, and it springs off that).</summary>
    public static IEnumerator PackLaunch(BaseEnemy carrier, BaseEnemy flyer, List<GameObject> fx)
    {
        Transform target = carrier.player;
        bool brace = carrier is ShieldEnemy, small = flyer.Pack == PackKind.Small;
        carrier.PackBegin();
        flyer.PackBegin();
        Call(carrier, flyer);
        if (brace) carrier.PackPlay(PackBrace, 0.15f);

        // The flyer comes to the carrier: to its throwing hand, or behind its shield.
        for (float t = 0f; ; t += Time.deltaTime)
        {
            if (Broken(carrier, flyer) || t > GatherSeconds) yield break;
            Vector3 toPlayer = Flat(target.position - carrier.transform.position).normalized;
            Vector3 spot = carrier.transform.position + (brace ? -toPlayer * 1.1f : Vector3.Cross(Vector3.up, toPlayer) * 0.9f);
            carrier.PackStill();
            carrier.PackFace(target.position);
            flyer.PackRun(spot, flyer.chaseSpeed * 1.6f);
            flyer.PackFace(spot);
            if (Flat(flyer.transform.position - spot).magnitude < 0.6f) break;
            yield return null;
        }

        // Up onto the carrier, the floor marked where it will come down.
        Vector3 land = Floor(target.position);
        fx.Add(Mark(land, carrier.launchRadius, LiftSeconds + FlightSeconds));
        if (!brace) carrier.PackPlay(PackThrow);
        flyer.PackPlay(PackLeap);
        flyer.PackStill();
        Vector3 from = flyer.transform.position;
        for (float t = 0f; t < LiftSeconds; t += Time.deltaTime)
        {
            if (Broken(carrier, flyer)) yield break;
            Vector3 perch = carrier.transform.position + Vector3.up * 1.3f + Flat(land - carrier.transform.position).normalized * 0.3f;
            flyer.PackPlace(Vector3.Lerp(from, perch, Ease(t / LiftSeconds)));
            flyer.PackFace(land);
            carrier.PackStill();
            carrier.PackFace(land);
            yield return null;
        }

        // Thrown: from here it's only the flyer's to lose.
        carrier.PlaySound(ThrowSound);
        GameObject trail = FoeFx.Play("Foe_Charge", flyer.Middle, flyer.transform);
        Vector3 start = flyer.transform.position;
        for (float t = 0f; t < FlightSeconds; t += Time.deltaTime)
        {
            if (!flyer.PackHolds) { FoeFx.Fade(trail); yield break; }
            float k = t / FlightSeconds;
            flyer.PackPlace(Vector3.Lerp(start, land, k) + Vector3.up * (carrier.launchArc * 4f * k * (1f - k)));
            if (small) flyer.transform.Rotate(Vector3.right, 900f * Time.deltaTime, Space.Self);
            yield return null;
        }
        FoeFx.Fade(trail);

        // Down.
        flyer.transform.rotation = Quaternion.LookRotation(Flat(land - start).sqrMagnitude > 0.01f ? Flat(land - start) : flyer.transform.forward);
        if (flyer.navAgent.isOnNavMesh) flyer.navAgent.Warp(land);
        flyer.PackPlace(land);
        FoeFx.Play("Foe_Slam", land, scale: carrier.launchRadius / 2f);
        flyer.PlaySound(LandSound);
        if (flyer.PlayerWithin(land, carrier.launchRadius))
        {
            flyer.PackHit(small ? flyer.lightAttackDamage * 1.5f : flyer.heavyAttackDamage * carrier.launchDamage, flyer.heavyAttackPoiseDamage);
            if (small) flyer.OnLightAttackLanded(); // a biter's bite: it bleeds
        }
        flyer.PackPlay(PackLand, 0.05f);
        carrier.PackEnd();

        // ...and a moment getting up, open.
        for (float t = 0f; t < LandSeconds; t += Time.deltaTime)
        {
            if (!flyer.PackHolds) yield break;
            flyer.PackPlace(land);
            yield return null;
        }
    }
    #endregion

    #region Pincer
    // The line the two take through the player: a's own side and the one across from it, or turned from that till
    // there's floor both ways.
    private static bool PincerAxis(BaseEnemy a, Vector3 centre, out Vector3 axis)
    {
        Vector3 prefer = Flat(a.transform.position - centre).normalized;
        if (prefer == Vector3.zero) prefer = a.transform.forward;
        centre = Floor(centre);
        for (int i = 0; i < 12; i++) // 0, 15 one way, 15 the other, 30... round to square across
        {
            axis = Quaternion.Euler(0f, (i + 1) / 2 * 15f * (i % 2 == 0 ? -1f : 1f), 0f) * prefer;
            if (!NavMesh.Raycast(centre, centre + axis * a.pincerReach, out _, NavMesh.AllAreas)
                && !NavMesh.Raycast(centre, centre - axis * a.pincerReach, out _, NavMesh.AllAreas)) return true;
        }
        axis = prefer;
        return false;
    }

    /// <summary>The two get either side of the player, and cross through them.</summary>
    public static IEnumerator PackPincer(BaseEnemy a, BaseEnemy b, List<GameObject> fx)
    {
        Transform target = a.player;
        if (!PincerAxis(a, target.position, out Vector3 axis)) yield break; // no room either side of the player
        a.PackBegin();
        b.PackBegin();
        Call(a, b);

        // Round to either side: a stays its side, b takes the far one.
        for (float t = 0f; ; t += Time.deltaTime)
        {
            if (Broken(a, b)) yield break;
            Vector3 sideA = Floor(target.position + axis * a.pincerReach), sideB = Floor(target.position - axis * a.pincerReach);
            a.PackRun(sideA, a.chaseSpeed * 1.5f);
            b.PackRun(sideB, b.chaseSpeed * 1.5f);
            a.PackFace(target.position);
            b.PackFace(target.position);
            if (Flat(a.transform.position - sideA).magnitude < 1f && Flat(b.transform.position - sideB).magnitude < 1f) break;
            if (t > GatherSeconds + 0.8f) break; // as near as they got: good enough if they're still across from each other
            yield return null;
        }

        // The lane between them shows, both coiled; if the player's no longer between, or something is, it's off.
        Vector3 fromA = a.transform.position, fromB = b.transform.position;
        if (Vector3.Angle(Flat(fromA - target.position), Flat(fromB - target.position)) < 120f || Flat(fromB - fromA).magnitude < 3f) yield break;
        if (NavMesh.Raycast(fromA, fromB, out _, NavMesh.AllAreas)) yield break;
        GameObject lane = Lane(fromA, fromB, a.pincerWidth);
        fx.Add(lane);
        a.PackPlay(PackLunge);
        b.PackPlay(PackLunge);
        for (float t = 0f; t < CoilSeconds; t += Time.deltaTime)
        {
            if (Broken(a, b)) yield break;
            a.PackStill();
            b.PackStill();
            a.PackFace(fromB);
            b.PackFace(fromA);
            yield return null;
        }

        // Through, passing each other.
        a.PlaySound(CrossSound);
        FoeFx.Play("Foe_Evade", fromA, Quaternion.LookRotation(Flat(fromB - fromA)));
        FoeFx.Play("Foe_Evade", fromB, Quaternion.LookRotation(Flat(fromA - fromB)));
        Vector3 pass = Vector3.Cross(Vector3.up, Flat(fromB - fromA).normalized) * 0.45f;
        bool hit = false;
        for (float t = 0f; t < CrossSeconds; t += Time.deltaTime)
        {
            if (Broken(a, b)) yield break;
            float k = Ease(t / CrossSeconds);
            Vector3 aside = pass * Mathf.Sin(k * Mathf.PI);
            a.PackPlace(Vector3.Lerp(fromA, fromB, k) + aside);
            b.PackPlace(Vector3.Lerp(fromB, fromA, k) - aside);
            float reach = a.pincerWidth / 2f + 0.5f;
            if (!hit && (a.PlayerWithin(a.transform.position, reach) || a.PlayerWithin(b.transform.position, reach)))
            {
                hit = true;
                a.PackHit((a.heavyAttackDamage + b.heavyAttackDamage) * a.pincerDamage, Mathf.Max(a.heavyAttackPoiseDamage, b.heavyAttackPoiseDamage));
                FoeFx.Play("Foe_Swing", target.position + Vector3.up, a.transform.rotation);
            }
            yield return null;
        }
        if (lane != null) Destroy(lane);
        a.PackPlace(Floor(fromB));
        b.PackPlace(Floor(fromA));

        for (float t = 0f; t < CrossRest; t += Time.deltaTime)
        {
            if (Broken(a, b)) yield break;
            yield return null;
        }
    }
    #endregion

    #region Bowl
    /// <summary>The kicker sends the spinner down a lane at the player.</summary>
    public static IEnumerator PackBowl(BaseEnemy kicker, BaseEnemy spinner, List<GameObject> fx)
    {
        Transform target = kicker.player;
        kicker.PackBegin();
        spinner.PackBegin();
        Call(kicker, spinner);

        // The kicker gets behind it.
        for (float t = 0f; ; t += Time.deltaTime)
        {
            if (Broken(kicker, spinner) || t > GatherSeconds) yield break;
            Vector3 spot = Floor(spinner.transform.position - Flat(target.position - spinner.transform.position).normalized * 1.3f);
            kicker.PackRun(spot, kicker.chaseSpeed * 1.6f);
            kicker.PackFace(spinner.transform.position);
            spinner.PackStill();
            spinner.PackFace(target.position);
            if (Flat(kicker.transform.position - spot).magnitude < 0.6f) break;
            yield return null;
        }

        // The lane shows as the boot goes back, the spinner winding up where it stands.
        Vector3 from = spinner.transform.position, along = Flat(target.position - from).normalized;
        float length = kicker.bowlLength;
        if (NavMesh.Raycast(from, from + along * length, out NavMeshHit edge, NavMesh.AllAreas)) length = Vector3.Distance(from, edge.position);
        if (along == Vector3.zero || length < 4f) yield break;
        GameObject lane = Lane(from, from + along * length, 1.8f);
        fx.Add(lane);
        kicker.PackStill();
        kicker.PackPlay(PackKick);
        (spinner as SpinningEnemy)?.EnableAxeHitbox();
        for (float t = 0f; t < KickSeconds; t += Time.deltaTime)
        {
            if (Broken(kicker, spinner)) yield break;
            kicker.PackFace(from);
            spinner.PackPlace(from);
            spinner.transform.Rotate(Vector3.up, 720f * Time.deltaTime, Space.World);
            yield return null;
        }

        // Kicked: it goes till the lane ends or something stops it.
        kicker.PlaySound(ThrowSound);
        FoeFx.Play("Foe_Swing", from + Vector3.up * 0.5f, Quaternion.LookRotation(along));
        kicker.PackEnd();
        GameObject trail = FoeFx.Play("Foe_Charge", spinner.Middle, Quaternion.LookRotation(along), spinner.transform);
        bool struck = false;
        for (float gone = 0f; gone < length - 0.5f; )
        {
            if (!spinner.PackHolds) { FoeFx.Fade(trail); yield break; }
            float step = kicker.bowlSpeed * Time.deltaTime;
            gone += step;
            if (!spinner.PackSlide(along * step)) break;
            if (!struck && spinner.PlayerWithin(spinner.transform.position, 1.5f)) // through the player (its axe may catch them too: one blow, they're unhurtable for a moment after)
            {
                struck = true;
                spinner.PackHit(spinner.heavyAttackDamage * kicker.bowlDamage, spinner.heavyAttackPoiseDamage);
            }
            spinner.transform.Rotate(Vector3.up, 1440f * Time.deltaTime, Space.World);
            yield return null;
        }
        FoeFx.Fade(trail);
        if (lane != null) Destroy(lane);
        (spinner as SpinningEnemy)?.DisableAxeHitbox();

        // Dizzy.
        for (float t = 0f; t < DizzySeconds; t += Time.deltaTime)
        {
            if (!spinner.PackHolds) yield break;
            spinner.PackPlace(spinner.transform.position);
            yield return null;
        }
    }
    #endregion

    #region Firebrand
    /// <summary>The caster lights a ball of fire in the thrower's hand; the thrower lobs it. The caster isn't held for
    /// it, but the fire's its: stagger either while it kindles and it goes out.</summary>
    public static IEnumerator PackFirebrand(BaseEnemy caster, BaseEnemy thrower, List<GameObject> fx)
    {
        Transform target = thrower.player;
        thrower.PackBegin();
        Call(caster, thrower);
        caster.PlaySound(KindleSound);

        GameObject thread = FoeFx.Play("Foe_Link", caster.Middle), orb = FoeFx.Play("Foe_Orb", thrower.Hand);
        fx.Add(thread);
        fx.Add(orb);
        bool thrown = false;
        for (float t = 0f; t < KindleSeconds; t += Time.deltaTime)
        {
            if (!caster.PackAble || !thrower.PackHolds) yield break;
            thrower.PackStill();
            thrower.PackFace(target.position);
            if (!thrown && t >= KindleSeconds - ThrowAt) { thrown = true; thrower.PackPlay(PackThrow); }
            Vector3 held = thrower.Hand + Vector3.up * 0.25f;
            Stretch(thread, caster.Middle, held);
            if (orb != null)
            {
                orb.transform.position = held;
                orb.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, t / KindleSeconds);
            }
            yield return null;
        }

        // Lobbed: nothing stops it now.
        if (thread != null) Destroy(thread);
        thrower.PlaySound(ThrowSound);
        Vector3 start = orb != null ? orb.transform.position : thrower.Hand, land = Floor(target.position);
        fx.Add(Mark(land, thrower.fireRadius, LobSeconds));
        for (float t = 0f; t < LobSeconds; t += Time.deltaTime)
        {
            float k = t / LobSeconds;
            if (orb != null) orb.transform.position = Vector3.Lerp(start, land, k) + Vector3.up * (3f * 4f * k * (1f - k));
            if (thrower.PackHolds) thrower.PackStill();
            yield return null;
        }
        if (orb != null) Destroy(orb);
        FoeFx.Play("Foe_Blast", land, scale: thrower.fireRadius / 2f);
        FMODUnity.RuntimeManager.PlayOneShot(BlastSound, land);
        if (thrower != null && thrower.PlayerWithin(land, thrower.fireRadius))
            thrower.PackHit(thrower.heavyAttackDamage * thrower.fireDamage, thrower.heavyAttackPoiseDamage);
    }
    #endregion

    #region Crossfire
    /// <summary>Two eyes fire by turns, a sight on the player from each. Neither is held: between its shots it does as
    /// it would.</summary>
    public static IEnumerator PackCrossfire(BaseEnemy first, BaseEnemy second, List<GameObject> fx)
    {
        Transform target = first.player;
        var eyes = new[] { first as EyeEnemy, second as EyeEnemy };
        var sights = new[] { FoeFx.Play("Foe_Sight", first.Middle), FoeFx.Play("Foe_Sight", second.Middle) };
        fx.AddRange(sights);
        Call(first, second);

        int shots = 0;
        float next = 0.4f;
        for (float t = 0f; t < 5f && shots < CrossfireShots; t += Time.deltaTime)
        {
            if (!first.PackAble && !second.PackAble) yield break;
            for (int i = 0; i < 2; i++)
            {
                if (sights[i] == null) continue;
                sights[i].SetActive(eyes[i].PackAble);
                Stretch(sights[i], eyes[i].Middle, target.position + Vector3.up * 1.2f);
            }

            EyeEnemy eye = eyes[shots % 2];
            if (t >= next && !eye.PackAble) shots++;            // it's out of it: the other carries on alone
            else if (t >= next && !eye.isAttacking)
            {
                eye.FireNow(0f);
                shots++;
                next = t + CrossfireGap;
            }
            yield return null;
        }
    }
    #endregion
}
