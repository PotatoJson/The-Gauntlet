using System.Collections;
using UnityEngine;

// Brutus up close. Now and then, instead of a blow, he grabs. In phase 1 one hand goes up (the left or the right) and swings
// down across in front of him, catching whoever it passes through (and following anyone who goes the way it's going: only a
// roll's i-frames, a parry, or being under the raised arm gets past it), lifts them overhead and hurls them into the ward he's facing (or, where it's broken, over the edge
// onto the spikes). In phase 2 he runs them through with a sword, lifts them on it, spins, and flings them away across the
// floor. Both can be rolled out of or parried: the grab closes on whatever is in front of him at that moment.
public partial class DemonBoss
{
    // Moments in the phase 1 grab clips (BrutusPoseBaker, keyed on his own skeleton), in seconds
    private const float GrabStepsIn = 0.4f, GrabSwings = 0.52f, GrabSwung = 0.86f, GrabReleases = 1.8f, GrabClipSeconds = 2.6f;
    private const float UnderTheArm = 12f;        // degrees round to the raised arm's side that it passes over
    private const float SwingWidth = 15f;         // degrees either side of his hand
    private const float SwingFollows = 200f;      // degrees a second he turns after someone going with the swing
    private const float GrabStandOff = 2.9f;      // where his hand comes down, ahead of him
    private const float GrabStepSpeed = 7f;
    private const float GrabReach = 4.4f;
    private const float StabLands = 14f / 24f;    // frame 14 of the stab-and-spin clip
    private const float SpinFrom = 24f / 24f, SpinTo = 44f / 24f, FlingAt = 46f / 24f;
    private const float GrappleClipSeconds = 2.45f;

    [Header("Grapple (close range)")]
    [SerializeField, Range(0f, 1f), Tooltip("In reach, how often he grabs rather than swings")]
    private float grappleChance = 0.3f;
    [SerializeField] private float grappleCooldown = 8f;
    [SerializeField, Tooltip("How far in front of him the player can be and still be caught")]
    private float grappleReach = 5f;
    [SerializeField, Tooltip("Hurled into a ward (phase 1)")]
    private float grabHurlDamage = 45f;
    [SerializeField, Tooltip("The sword going in (phase 2)")]
    private float stabDamage = 20f;
    [SerializeField, Tooltip("Flung off the blade (phase 2)")]
    private float flingDamage = 40f;
    [SerializeField] private float flingDistance = 9f;

    private float _nextGrapple;

    private bool TryGrapple()
    {
        if (Time.time < _nextGrapple || !CanPerformAction() || Random.value >= grappleChance) return false;

        _nextGrapple = Time.time + grappleCooldown;
        _rush = StartCoroutine(isPhase2 ? StabSpin() : GrabHurl());
        return true;
    }

    // Is the player there to be caught, right now: in front of him, close, and not rolling through it or parrying it?
    private bool InGrasp(float reach, float angle)
    {
        if (player == null || PlayerHealth.DebugInvincible) return false;
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        Vector3 gap = player.position - transform.position;
        if (Mathf.Abs(gap.y) > 3f) return false;
        gap.y = 0f;
        return gap.magnitude <= reach && Vector3.Angle(transform.forward, gap) < angle
               && (movement == null || !movement.Evades(gameObject));
    }

    private void BeginGrapple(string clip)
    {
        _rushing = true; // shares the charge's guards: nothing else starts, his last swing's timer can't cut it short
        isAttacking = true;
        if (_attackReset != null) StopCoroutine(_attackReset);
        _attackReset = null;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        FacePlayerImmediate();
        animator.CrossFadeInFixedTime(clip, 0.12f);
        PlayAttackSound();
    }

    private void EndGrapple()
    {
        _rushing = false;
        isAttacking = false;
        attackCooldownTimer = attackCooldown;
        if (!IsDead() && !isIntermission) navAgent.isStopped = false;
        _rush = null;
    }

    // Mid-attack his animation has charge of where he is and the agent only follows, so moving the agent isn't enough.
    private void Slide(Vector3 step)
    {
        navAgent.Move(step); // keeps him on the floor
        transform.position = new Vector3(navAgent.nextPosition.x, transform.position.y, navAgent.nextPosition.z);
    }

    private IEnumerator GrabHurl()
    {
        bool leftHand = Random.value < 0.5f;
        BeginGrapple(leftHand ? "GrabLeft" : "GrabRight");
        Transform hand = animator.GetBoneTransform(leftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        float way = leftHand ? 1f : -1f; // which way it swings: the left hand to his right
        float swept = float.NaN;         // where the hand was last, in degrees that way from straight ahead
        bool caught = false;
        float clock = 0f;
        for (; clock < GrabSwung && !caught; clock += Time.deltaTime)
        {
            float off = Bearing(player.position) * way;
            if (clock < GrabSwings) FacePlayer();
            else if (off > 0f) transform.Rotate(0f, way * Mathf.Min(off, SwingFollows * Time.deltaTime), 0f);
            // The step that goes with the swing: in to where his hand comes down, if they're further off than that.
            if (clock > GrabStepsIn && Flat(player.position - transform.position).magnitude > GrabStandOff)
                Slide(transform.forward * (GrabStepSpeed * Time.deltaTime));

            if (clock >= GrabSwings)
            {
                float at = Bearing(hand.position) * way;
                off = Bearing(player.position) * way;
                float from = float.IsNaN(swept) ? at : Mathf.Min(swept, at);
                swept = at;
                caught = off > -UnderTheArm && off > from - SwingWidth && off < at + SwingWidth && InGrasp(GrabReach, 100f);
            }
            yield return null;
        }

        if (!caught)
        {
            yield return new WaitForSeconds(GrabClipSeconds - clock);
            EndGrapple();
            yield break;
        }

        // Caught: in his fist, up over his head.
        Transform knuckles = animator.GetBoneTransform(leftHand ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        _holdAt = () => knuckles != null ? knuckles.position : hand.position;
        Catch("Tut_Fall"); // kicking
        ViewHeld(transform.position + RoomySide(transform.position, transform.forward) * 9f + transform.forward * 2f + Vector3.up * 2.4f);
        for (; clock < GrabReleases; clock += Time.deltaTime) yield return null;

        // Hurled the way he faces: into the ward there, or over the edge where there's none.
        Vector3 along = transform.forward;
        along.y = 0f;
        WardRing.Pane pane = null;
        Vector3 wardPoint = transform.position + along.normalized * WardRing.EdgeDistance(transform.position, along);
        if (_wards != null) _wards.Cast(transform.position, along, out pane, out wardPoint);
        yield return Throw(along.normalized, pane, wardPoint, false, grabHurlDamage);
        EndGrapple();
    }

    // Degrees to the right of straight ahead.
    private float Bearing(Vector3 point) => Vector3.SignedAngle(transform.forward, Flat(point - transform.position), Vector3.up);

    private IEnumerator StabSpin()
    {
        BeginGrapple("StabSpin");
        float clock = 0f;
        for (; clock < StabLands; clock += Time.deltaTime)
        {
            if (clock < StabLands * 0.6f) FacePlayer();
            yield return null;
        }

        if (!InGrasp(grappleReach, 60f))
        {
            yield return new WaitForSeconds(GrappleClipSeconds - clock);
            EndGrapple();
            yield break;
        }

        // Run through, and lifted on the blade.
        Transform tip = BladeTip(rightSword);
        _holdAt = () => (tip != null ? tip.position : transform.position + transform.forward * 3f + Vector3.up * 4f) - Vector3.up * 1.4f;
        Catch();
        ViewHeld(transform.position + RoomySide(transform.position, transform.forward) * 10f + transform.forward * 2f + Vector3.up * 3.2f);
        playerHealth.TakeDamage(stabDamage, 0, gameObject);
        BrutusFx.Skewer(player.position + Vector3.up * 0.4f, transform.forward, Hue.Hell);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Combat/Impact_Heavy", player.position);

        // The spin: a turn and a quarter, so he lets go facing somewhere new.
        Quaternion from = transform.rotation;
        for (; clock < FlingAt; clock += Time.deltaTime)
        {
            float u = Mathf.InverseLerp(SpinFrom, SpinTo, clock);
            transform.rotation = from * Quaternion.Euler(0f, 450f * Mathf.SmoothStep(0f, 1f, u), 0f);
            if (u > 0f && u < 1f && PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.right, 0.02f);
            yield return null;
        }

        // Flung off the blade, outwards, landing on the floor short of the edge.
        Vector3 away = player.position - transform.position;
        away.y = 0f;
        away.Normalize();
        // Measured along his floor, not from up on the blade.
        Vector3 start = player.position;
        Vector3 under = new Vector3(start.x, transform.position.y, start.z);
        float reach = Mathf.Min(flingDistance, WardRing.EdgeDistance(under, away) - 4.5f);
        float feet = _heldController != null ? _heldController.height * 0.5f - _heldController.center.y : 0.9f;
        Vector3 land = EnemyFx.FloorUnder(under + away * Mathf.Max(0.5f, reach) + Vector3.up * 2f) + Vector3.up * feet;
        ReleasePlayer(true);
        BrutusFx.Hurl(start, away, Hue.Hell);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Attack", transform.position);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float u = t / 0.5f;
            player.position = Vector3.Lerp(start, land, u) + Vector3.up * (2.5f * 4f * u * (1f - u));
            yield return null;
        }
        player.position = land;
        if (_heldController != null) _heldController.enabled = true;
        BrutusFx.Slam(land, 2.4f, Hue.Hell);
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(away, 0.2f);
        playerHealth.TakeDamage(flingDamage, 999, gameObject);
        KeepOnFloor();

        yield return new WaitForSeconds(0.3f);
        EndHeldView();
        yield return new WaitForSeconds(Mathf.Max(0f, GrappleClipSeconds - FlingAt - 0.8f));
        EndGrapple();
    }

    // The far end of a sword: the blade trail sits there.
    private Transform BladeTip(GameObject sword)
    {
        foreach (TrailRenderer trail in _bladeTrails)
            if (trail != null && sword != null && trail.transform.IsChildOf(sword.transform)) return trail.transform;
        return sword != null ? sword.transform : null;
    }
}
