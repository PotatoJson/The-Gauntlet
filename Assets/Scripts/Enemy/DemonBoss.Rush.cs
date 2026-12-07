using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Brutus's arena and his charge. The fight raises a ring of fire wards round the edge of his platform, over the spikes.
// He charges in a straight line, very fast: a player who rolls clear leaves him to smash into a ward and stand there
// dazed for a moment; a player who doesn't is caught. In phase 1 he digs in, takes them in both hands, turns a full circle
// and slings them into the ward ahead; in phase 2 he carries them to the edge and throws them. Each ward takes two blows. His roar
// into phase 2 (a short cutscene) breaks every ward, and from then on a throw goes over the edge onto the spikes.
public partial class DemonBoss
{
    private const float BodyRadius = 1.8f;      // how far in front of him the ward stops him
    private const float ThrowRelease = 0.45f;   // frame 11 of the throw clip
    private const float CarryHeight = 2.8f, CarryAhead = 2.2f;
    private const float BounceBack = 4f;        // how far back off the ward a thrown player lands, behind him

    [Header("Wards")]
    [SerializeField] private GameObject wardPostPrefab;
    [SerializeField] private Material wardPostMaterial;

    [Header("Rush")]
    [SerializeField, Tooltip("How fast he charges, in metres a second")]
    private float rushSpeed = 26f;
    [SerializeField, Tooltip("How long he winds up; for the first part of it he still turns to follow the player")]
    private float rushWindupSeconds = 1f;
    [SerializeField, Range(0f, 1f), Tooltip("Of the wind-up, how much he spends turning before the line is set")]
    private float rushAimShare = 0.55f;
    [SerializeField, Tooltip("How close the player has to be to his path to be caught")]
    private float rushCatchRadius = 2.2f;
    [SerializeField, Tooltip("Thrown into a ward")]
    private float rushThrowDamage = 55f;
    [SerializeField, Tooltip("How long he stands dazed after charging into a ward")]
    private float rushStunSeconds = 2f;
    [SerializeField] private float rushCooldown = 4f;
    [SerializeField, Tooltip("He charges at a player at least this far away")]
    private float rushMinDistance = 5f;

    private WardRing _wards;
    private bool _rushing, _carrying;
    private float _nextRush;
    private PlayerMovement _heldMovement;
    private CharacterController _heldController;
    private Coroutine _rush;

    // The fight starts: the wards come up round the floor he stands on.
    private void RaiseWards()
    {
        if (_wards != null || wardPostPrefab == null) return;

        Vector3 centre = transform.position;
        EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
        if (spawner != null)
        {
            ChamberData chamber = spawner.chambers.Find(c => c.activeEnemies.Contains(gameObject));
            if (chamber != null && chamber.chamberTriggers.Count > 0 && chamber.chamberTriggers[0] != null)
                centre = chamber.chamberTriggers[0].bounds.center;
        }
        _wards = WardRing.Raise(centre, wardPostPrefab, wardPostMaterial);
        _nextRush = Time.time + rushCooldown * 0.5f;
    }

    private bool TryRush(float distance)
    {
        if (distance < rushMinDistance || Time.time < _nextRush || !CanPerformAction() || _wards == null) return false;

        _nextRush = Time.time + rushCooldown;
        _rush = StartCoroutine(Rush());
        return true;
    }

    private IEnumerator Rush()
    {
        if (_attackReset != null) StopCoroutine(_attackReset); // the last swing's timer has nothing to do with this
        _attackReset = null;
        _rushing = true;
        isAttacking = true;
        _outOfReachSeconds = 0f;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        animator.CrossFadeInFixedTime("RushWindup", 0.15f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Roar", transform.position);
        Hue hue = BrutusFx.HueOf(isPhase2);
        BrutusFx.Windup(transform, hue, rushWindupSeconds);

        // He turns to follow the player, then the line is set: a burning stripe on the floor shows where it runs.
        Vector3 along = transform.forward;
        Vector3 stop = transform.position;
        WardRing.Pane pane = null;
        Vector3 wardPoint = Vector3.zero;
        GameObject lane = null;
        Material laneMaterial = null;
        for (float elapsed = 0f; elapsed < rushWindupSeconds; elapsed += Time.deltaTime)
        {
            if (elapsed < rushWindupSeconds * rushAimShare)
            {
                Vector3 toPlayer = player.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    along = toPlayer.normalized;
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(along), 540f * Time.deltaTime);
                }
            }
            else if (lane == null)
            {
                transform.rotation = Quaternion.LookRotation(along);
                stop = RushStop(along, out pane, out wardPoint);
                lane = Lane(transform.position, stop, out laneMaterial);
            }
            if (laneMaterial != null)
                laneMaterial.SetFloat("_Rise", Mathf.InverseLerp(rushWindupSeconds * rushAimShare, rushWindupSeconds * 0.85f, elapsed));
            yield return null;
        }
        if (lane == null) stop = RushStop(along, out pane, out wardPoint);
        if (lane != null) Destroy(lane);

        // The charge.
        animator.CrossFadeInFixedTime("RushRun", 0.06f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Brutus_Rush", transform.position);
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        _wake = new BrutusFx.Wake(transform, hue);
        float stepClock = 0f;
        while (Vector3.Distance(Flat(transform.position), Flat(stop)) > 0.05f)
        {
            transform.position = Vector3.MoveTowards(transform.position, new Vector3(stop.x, transform.position.y, stop.z), rushSpeed * Time.deltaTime);
            navAgent.nextPosition = transform.position;

            stepClock += Time.deltaTime;
            if (stepClock > 0.16f)
            {
                stepClock = 0f;
                FMODUnity.RuntimeManager.PlayOneShot("event:/Enemies/Grunt_Footstep", transform.position);
                BrutusFx.Step(transform.position, 1.2f, hue);
                if (PlayerCamera.Instance != null && GetDistanceToPlayer() < 12f) PlayerCamera.Instance.Kick(along, 0.04f);
            }

            if (!_carrying)
            {
                Vector3 gap = player.position - transform.position;
                if (Mathf.Abs(gap.y) < 3f && Flat(gap).magnitude < rushCatchRadius
                    && (movement == null || !movement.Evades(gameObject)) && !PlayerHealth.DebugInvincible)
                {
                    if (!isPhase2)
                    {
                        yield return SpinAndSling(along);
                        EndRush();
                        yield break;
                    }
                    Catch();
                    // From beside the far end of the run: he comes at the camera with them, and throws them past it.
                    Vector3 near = stop - along * 4f;
                    ViewHeld(near + RoomySide(near, along) * 9f + Vector3.up * 3.2f);
                    animator.CrossFadeInFixedTime("RushCarry", 0.08f);
                }
            }
            yield return null;
        }
        navAgent.Warp(transform.position);
        EndWake();

        if (_carrying) yield return Throw(along, pane, wardPoint);
        else yield return Crash(pane, wardPoint);
        EndRush();
    }

    private BrutusFx.Wake _wake;
    private System.Collections.Generic.List<FxPiece> _whirl;

    private void EndWake()
    {
        _wake?.End();
        _wake = null;
        if (_whirl != null) foreach (FxPiece piece in _whirl) if (piece != null) piece.End(0.2f);
        _whirl = null;
    }

    private void EndRush()
    {
        EndWake();
        _rushing = false;
        isAttacking = false;
        attackCooldownTimer = attackCooldown * 0.5f;
        if (!IsDead() && !isIntermission) navAgent.isStopped = false;
        _rush = null;
    }

    // Moments in the spin clip (BrutusPoseBaker), in seconds
    private const float SpinSnatches = 0.14f, SpinBegins = 0.4f, SpinEnds = 0.7f, SpinLetsGo = 0.72f, SpinClipSeconds = 1.78f;
    private const float SkidSpeed = 9f;

    // Phase 1: the charge stops dead on them. Both hands, a full circle, and into the ward he was charging at.
    private IEnumerator SpinAndSling(Vector3 along)
    {
        Transform left = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), right = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        _holdAt = () => (left.position + right.position) * 0.5f + transform.forward * 0.35f;
        Catch("Tut_Fall");
        animator.CrossFadeInFixedTime("RushSpin", 0.06f);
        EndWake();
        BrutusFx.Skid(transform.position, along, Hue.Fire);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Combat/Impact_Heavy", transform.position);
        ViewHeld(transform.position + RoomySide(transform.position, along) * 9.5f + along * 3f + Vector3.up * 3f);

        Quaternion from = Quaternion.LookRotation(along);
        bool swung = false, beat = false;
        for (float clock = 0f; clock < SpinLetsGo; clock += Time.deltaTime)
        {
            // The last of the charge's speed, skidded off.
            if (clock < 0.25f) Slide(along * (SkidSpeed * (1f - clock / 0.25f) * Time.deltaTime));
            float u = Mathf.InverseLerp(SpinBegins, SpinEnds, clock);
            transform.rotation = from * Quaternion.Euler(0f, 360f * Mathf.Pow(u, 1.5f), 0f); // faster and faster, right up to letting go
            if (u > 0f && !swung)
            {
                swung = true;
                _whirl = BrutusFx.Whirl(transform, Hue.Fire);
                _holdTurn = () => Quaternion.LookRotation(Vector3.up, transform.forward); // feet in his hands, flung straight out
                FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Attack", transform.position);
            }
            if (u > 0f && u < 1f && PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.right, 0.03f);
            // All but stopped for a moment, at full stretch, and then let go.
            if (u >= 0.94f && !beat)
            {
                beat = true;
                HitFeel.SlowBeat(0.05f, 0.14f, 0.04f);
                HitFeel.Rumble(0.6f, 0.9f, 0.2f);
                BrutusFx.Gather(player.position, Hue.Fire);
            }
            yield return null;
        }
        transform.rotation = from;
        EndWake();
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(along, 0.2f);

        _wards.Cast(transform.position, along, out WardRing.Pane pane, out Vector3 wardPoint);
        yield return Throw(along, pane, wardPoint, false);
        yield return new WaitForSeconds(Mathf.Max(0f, SpinClipSeconds - SpinLetsGo - 1.3f)); // what the throw didn't take
    }

    // The far end of the charge: just short of the ward in the way, or of the edge of the floor where there's none.
    private Vector3 RushStop(Vector3 along, out WardRing.Pane pane, out Vector3 wardPoint)
    {
        bool ward = _wards.Cast(transform.position, along, out pane, out wardPoint);
        float reach = ward && !pane.Broken
            ? Vector3.Distance(Flat(transform.position), Flat(wardPoint)) - BodyRadius
            : WardRing.EdgeDistance(transform.position, along) - BodyRadius * 0.6f;
        Vector3 stop = transform.position + along * Mathf.Max(0f, reach);
        if (NavMesh.SamplePosition(stop, out NavMeshHit onFloor, 2f, NavMesh.AllAreas)) stop = onFloor.position;
        return stop;
    }

    // The line it will run, burning on the floor.
    private GameObject Lane(Vector3 from, Vector3 to, out Material material)
    {
        Vector3 along = Flat(to - from);
        float length = along.magnitude;
        GameObject lane = new GameObject("RushLane", typeof(MeshFilter), typeof(MeshRenderer));
        lane.transform.SetPositionAndRotation(EnemyFx.FloorUnder(from + Vector3.up) + Vector3.up * 0.05f,
            Quaternion.LookRotation(Vector3.down, along.normalized)); // its local y runs along the floor
        float half = BodyRadius;
        Mesh mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f), new Vector3(half, length, 0f), new Vector3(-half, length, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        lane.GetComponent<MeshFilter>().sharedMesh = mesh;
        material = BrutusFx.Lane(half * 2f, length, BrutusFx.HueOf(isPhase2));
        lane.GetComponent<MeshRenderer>().sharedMaterial = material;
        Destroy(lane, 5f);
        return lane;
    }

    // In his arms, carried along in front of him.
    private void Catch(string heldClip = "KnockbackHit")
    {
        _carrying = true;
        _caughtAt = Time.time;
        _caughtFrom = player.position;
        _heldMovement = player.GetComponent<PlayerMovement>();
        _heldController = player.GetComponent<CharacterController>();
        if (_heldMovement != null) _heldMovement.enabled = false;
        if (_heldController != null) _heldController.enabled = false;
        if (playerManager != null) playerManager.SetPlayerState(PlayerState.Staggered);
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.SuspendWhileRunning(this);
        Animator held = player.GetComponentInChildren<Animator>();
        if (held != null) held.CrossFadeInFixedTime(heldClip, 0.1f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Enemies/Grabber_Grab", player.position);
        BrutusFx.Snatch(player.position + Vector3.up * 0.4f, BrutusFx.HueOf(isPhase2));
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.forward, 0.12f);
    }

    // Where a held player goes, if not out in front of him at chest height (a grab overhead, a blade).
    private System.Func<Vector3> _holdAt;
    private System.Func<Quaternion> _holdTurn; // ...and which way up, if not upright and facing him
    private float _caughtAt;
    private Vector3 _caughtFrom;
    private const float SnatchSeconds = 0.1f;  // from where they stood into his hands

    // The camera while he has the player: one spot, set when he takes them, turning to keep the two of them in frame.
    // (Their own camera follows the player, whom he's swinging about overhead or running across the floor with.)
    private CutsceneCamera _heldView;
    private Vector3 _heldSpot;

    private void ViewHeld(Vector3 spot)
    {
        EndHeldView();
        _heldSpot = InTheClear(spot, transform.position + Vector3.up * 3.5f);
        _heldView = CutsceneCamera.BeginView();
    }

    private void EndHeldView()
    {
        if (_heldView != null) _heldView.End();
        _heldView = null;
    }

    private void UpdateHeldView()
    {
        if (_heldView == null || player == null) return;
        float step = 1f - Mathf.Exp(-9f * Time.deltaTime);
        _heldView.Position = Vector3.Lerp(_heldView.Position, _heldSpot, step);
        Vector3 between = Vector3.Lerp(transform.position + Vector3.up * 3f, player.position, _carrying ? 0.5f : 0.75f);
        _heldView.Look = Vector3.Lerp(_heldView.Look, between, step);
    }

    // The side of a line (right or left of it) with more floor.
    private static Vector3 RoomySide(Vector3 from, Vector3 along)
    {
        Vector3 right = Vector3.Cross(Vector3.up, Flat(along).normalized);
        return WardRing.EdgeDistance(from, right) >= WardRing.EdgeDistance(from, -right) ? right : -right;
    }

    private void LateUpdate()
    {
        UpdateHeldView();
        if (!_carrying || player == null) return;
        Vector3 at = _holdAt != null ? _holdAt() : transform.position + transform.forward * CarryAhead + Vector3.up * CarryHeight;
        player.position = Vector3.Lerp(_caughtFrom, at, (Time.time - _caughtAt) / SnatchSeconds);
        player.rotation = _holdTurn != null ? _holdTurn() : Quaternion.LookRotation(-transform.forward);
    }

    // Lets go of the player wherever they are, controls back. Also for anything that cuts the charge short.
    private void ReleasePlayer(bool keepFalling = false)
    {
        if (!_carrying) return;
        _carrying = false;
        _holdAt = null;
        _holdTurn = null;
        player.rotation = Quaternion.LookRotation(-Flat(transform.forward)); // the right way up again
        if (!keepFalling && _heldController != null) _heldController.enabled = true;
        if (_heldMovement != null) _heldMovement.enabled = true;
        if (playerManager != null) playerManager.SetPlayerState(PlayerState.Idle);
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.RestoreWhenReleased(this);
    }

    private IEnumerator Throw(Vector3 along, WardRing.Pane pane, Vector3 wardPoint, bool ownClip = true, float damage = -1f)
    {
        if (damage < 0f) damage = rushThrowDamage;
        if (ownClip)
        {
            animator.CrossFadeInFixedTime("RushThrow", 0.05f);
            yield return new WaitForSeconds(ThrowRelease);
        }
        if (player == null) yield break;

        bool ward = pane != null && !pane.Broken;
        Hue hue = BrutusFx.HueOf(isPhase2);
        BrutusFx.Hurl(player.position, along, hue);
        TrailRenderer ribbon = HellFx.Trail(player, player.position, 1f, 0.22f, hue);
        ribbon.emitting = true;
        Destroy(ribbon.gameObject, 1.2f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Attack", transform.position);
        if (ward)
        {
            // Into the ward: it holds, and the player takes the whole of it.
            Vector3 against = new Vector3(wardPoint.x, transform.position.y, wardPoint.z) - along * 0.7f;
            Vector3 from = player.position;
            ReleasePlayer(true);
            float hurtle = Mathf.Clamp(Vector3.Distance(from, against) / 40f, 0.12f, 0.45f); // from the middle of the floor, or right up against it
            for (float t = 0f; t < hurtle; t += Time.deltaTime)
            {
                player.position = Vector3.Lerp(from, against + Vector3.up * 1.5f, t / hurtle);
                yield return null;
            }
            _wards.Hit(pane, wardPoint + Vector3.up * 1.5f);
            BrutusFx.Splash(player.position, -along, hue);
            ribbon.emitting = false;
            FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Slam", wardPoint);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(along, 0.25f);

            // Off the ward and back past him onto the floor, so the knockdown (away from him) carries them inwards,
            // not out through the gap if this was the blow that broke it.
            float feet = _heldController != null ? _heldController.height * 0.5f - _heldController.center.y : 0.9f;
            Vector3 landing = EnemyFx.FloorUnder(new Vector3(wardPoint.x, transform.position.y, wardPoint.z) - along * BounceBack + Vector3.up) + Vector3.up * feet;
            Vector3 off = player.position;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float u = t / 0.25f;
                player.position = Vector3.Lerp(off, landing, u) + Vector3.up * (1.5f * 4f * u * (1f - u));
                yield return null;
            }
            player.position = landing;
            if (_heldController != null) _heldController.enabled = true;
            playerHealth.TakeDamage(damage, 999, gameObject); // a knockdown
            KeepOnFloor();
        }
        else
        {
            // No ward to stop them: over the edge and down onto the spikes.
            Vector3 from = player.position;
            // Clear of the floor's edge, and never through the walls of the pit: past them is the outside of the map.
            float reach = OverTheEdge(from, ref along);
            Vector3 over = from + along * reach + Vector3.up * 2f;
            ReleasePlayer(true);
            const float flight = 0.6f;
            for (float t = 0f; t < flight; t += Time.deltaTime)
            {
                float u = t / flight;
                player.position = Vector3.Lerp(from, over, u) + Vector3.up * (2.5f * 4f * u * (1f - u));
                yield return null;
            }
            Vector3 fallFrom = player.position;
            Vector3 spikes = fallFrom;
            spikes.y = PitFloor(fallFrom) + 0.9f;
            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                player.position = Vector3.Lerp(fallFrom, spikes, (t / 0.55f) * (t / 0.55f));
                yield return null;
            }
            player.position = spikes;
            BrutusFx.Splash(player.position, Vector3.up, Hue.Hell);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Spike_Trap", player.position);
            playerHealth.Kill(gameObject); // the spikes: no surviving that. Controller left off: he lies where he fell
        }
        yield return new WaitForSeconds(0.35f);
        EndHeldView();
        yield return new WaitForSeconds(0.45f);
    }

    // How far to throw them, that way, to go over the edge of the floor and into the pit. Where something stands in the
    // gap (a pillar against the edge), the throw turns a little to one side of it.
    private float OverTheEdge(Vector3 from, ref Vector3 along)
    {
        Vector3 floor = new Vector3(from.x, transform.position.y, from.z);
        Vector3 straight = along;
        for (int i = 0; i < 9; i++)
        {
            float turn = (i + 1) / 2 * (i % 2 == 0 ? 10f : -10f); // 0, -10, 10, -20, 20...
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * straight;
            float edge = WardRing.EdgeDistance(floor, way);
            float room = Mathf.Min(PitRoom(floor + Vector3.up * 2f, way), PitRoom(from, way));
            if (room < edge + 2.5f) continue;
            float far = Mathf.Min(edge + 3.5f, room - 1f);
            if (PitFloor(from + way * far + Vector3.up * 2f) > floor.y - 4f) continue; // a ledge over the pit (the way in)
            along = way;
            return far;
        }
        return WardRing.EdgeDistance(floor, along) + 1.5f;
    }

    // How far the pit goes on, that way, before its wall.
    private static float PitRoom(Vector3 from, Vector3 along)
    {
        float room = 30f;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, 0.5f, along, 30f, ~0, QueryTriggerInteraction.Ignore))
        {
            bool someone = hit.collider.GetComponentInParent<BaseEnemy>() != null || hit.collider.GetComponentInParent<PlayerHealth>() != null;
            if (!someone && hit.distance > 0f && hit.collider.name != "WardPane") room = Mathf.Min(room, hit.distance);
        }
        return room;
    }

    private static float PitFloor(Vector3 at) =>
        Physics.Raycast(at, Vector3.down, out RaycastHit floor, 40f, ~0, QueryTriggerInteraction.Ignore) ? floor.point.y : at.y - 12f;

    // The knockdown he's just dealt slides the player back the way they're facing away from: only as far as there's floor.
    private void KeepOnFloor()
    {
        if (playerManager == null || playerHealth.IsDead) return;
        Vector3 slide = -Flat(player.forward).normalized;
        float room = WardRing.EdgeDistance(player.position, slide) - 1.5f;
        // The slide dies away at 2 a second, so it carries half its starting speed in metres.
        playerManager.CurrentLungeSpeed = -Mathf.Clamp(room * 2f, 0f, -playerManager.CurrentLungeSpeed);
    }

    // Nobody in his arms: he ploughs into the ward and reels, or skids to a stop at the edge where there's none left.
    private IEnumerator Crash(WardRing.Pane pane, Vector3 wardPoint)
    {
        if (pane != null && !pane.Broken)
        {
            _wards.Hit(pane, wardPoint + Vector3.up * 2f);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Slam", wardPoint);
            BrutusFx.Crash(wardPoint, transform.forward, transform.position + Vector3.up * 6f, BrutusFx.HueOf(isPhase2));
            if (PlayerCamera.Instance != null && GetDistanceToPlayer() < 25f) PlayerCamera.Instance.Kick(transform.forward, 0.18f);
            animator.CrossFadeInFixedTime("RushStunned", 0.05f);
            BrutusFx.Daze(animator.GetBoneTransform(HumanBodyBones.Head), rushStunSeconds, 2.4f);
            yield return new WaitForSeconds(rushStunSeconds);
            animator.CrossFadeInFixedTime("HumanM@Idle01", 0.3f);
            yield break;
        }

        animator.CrossFadeInFixedTime("HumanM@Idle01", 0.2f);
        BrutusFx.Skid(transform.position, transform.forward, BrutusFx.HueOf(isPhase2));
        yield return new WaitForSeconds(0.7f);
    }

    // Anything that cuts the charge off (the roar, death) drops whoever he's carrying and clears up.
    private void StopRush()
    {
        // In his hands, or in the air from his throw: with the charge stopped there's nothing left running to land them.
        bool midAir = _rush != null && _heldController != null && !_heldController.enabled;
        if (_rush != null) StopCoroutine(_rush);
        _rush = null;
        EndWake();
        ReleasePlayer();
        if (midAir) SetDown();
        EndHeldView();
        _rushing = false;
    }

    // Dropped the way he had them: onto his floor, knocked down as any of his throws leaves them, which is also what
    // takes them out of the pose they were held in. Clear of him, since he comes out of the roar swinging and they can't
    // move until it's over, but no further than the floor's edge. Without this the roar's cutscene, which stills the
    // player, left them hanging in the air, and one already thrown stayed there for good.
    private const float SetDownClear = 7f;

    private void SetDown()
    {
        if (player == null || playerHealth == null || playerHealth.IsDead) return;

        Vector3 away = Flat(player.position - transform.position);
        if (away.sqrMagnitude < 0.01f) away = Flat(transform.forward);
        float far = Mathf.Min(Mathf.Max(away.magnitude, SetDownClear), Mathf.Max(0.5f, WardRing.EdgeDistance(transform.position, away) - 1.5f));
        float feet = _heldController.height * 0.5f - _heldController.center.y;
        _heldController.enabled = false;
        player.position = EnemyFx.FloorUnder(transform.position + away.normalized * far + Vector3.up * 2f) + Vector3.up * feet;
        _heldController.enabled = true;

        if (playerManager != null) playerManager.SetPlayerState(PlayerState.Staggered); // the knockdown's own end gives it back
        Animator held = player.GetComponentInChildren<Animator>();
        if (held != null) held.SetTrigger("KnockbackHit");
    }

    // Phase 2: his roar, seen in a short cutscene. It blasts out across the floor, and every ward breaks.
    private IEnumerator Enrage()
    {
        CutsceneCamera cut = CutsceneCamera.Begin();
        Vector3 feet = transform.position;
        Vector3 head = feet + Vector3.up * 5.2f;

        // Always from the same side: the middle of the floor, so there's room for the camera and the wards are behind
        // him. He turns to face it.
        Vector3 front = _wards != null ? Flat(_wards.Centre - feet) : transform.forward;
        if (front.magnitude < 3f) // on the middle already: from wherever there's most floor
        {
            front = transform.forward;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (WardRing.EdgeDistance(feet, way) > WardRing.EdgeDistance(feet, front) + 1f) front = way;
            }
        }
        front.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, front);
        transform.rotation = Quaternion.LookRotation(front);

        // Close, low, from in front: he draws himself up, the camera creeping in.
        Vector3 chest = feet + Vector3.up * 3.6f;
        Vector3 close = InTheClear(feet + front * 8f + side * 1.5f + Vector3.up * 1.3f, chest);
        cut.Position = close;
        cut.Look = chest;
        yield return cut.Shot(close, close - front * 0.8f, () => chest, () => chest + Vector3.up * 0.4f, 1.3f);

        // The roar.
        FMODUnity.RuntimeManager.PlayOneShot("event:/Boss/Boss_Roar", feet);
        cut.Shake = 0.25f;
        for (int ring = 0; ring < 5; ring++)
        {
            BrutusFx.RoarRing(feet, 4f + ring * 4f, head + front * 0.6f, front);
            yield return new WaitForSecondsRealtime(0.14f);
        }
        cut.Shake = 0.1f;

        // Wide, a cut to high and further back on the same line: the blast reaches the edge and the wards go, one after
        // another, round him.
        Vector3 wide = feet + Vector3.up * 2.2f;
        cut.Position = InTheClear(feet + front * 13.5f + side * 2f + Vector3.up * 7.5f, wide);
        cut.Look = wide;
        yield return new WaitForSecondsRealtime(0.3f);
        if (_wards != null) yield return _wards.ShatterAll(feet, 1.4f);
        cut.Shake = 0f;
        yield return new WaitForSecondsRealtime(1.1f);
        cut.End();
    }

    // A camera spot with a clear view: kept under the ceiling, and pulled in front of any wall between it and what it looks at.
    // Enemies, the player and the wards (glass) don't count as in the way.
    private Vector3 InTheClear(Vector3 spot, Vector3 lookAt)
    {
        if (Blocked(lookAt, Vector3.up, spot.y - lookAt.y + 2f, out RaycastHit roof)) spot.y = Mathf.Min(spot.y, roof.point.y - 1.5f);
        Vector3 toSpot = spot - lookAt;
        if (Blocked(lookAt, toSpot.normalized, toSpot.magnitude + 0.5f, out RaycastHit wall)) spot = lookAt + toSpot.normalized * Mathf.Max(1f, wall.distance - 0.8f);
        return spot;
    }

    private static bool Blocked(Vector3 from, Vector3 way, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool found = false;
        if (distance <= 0f) return false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, way, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<BaseEnemy>() != null || hit.collider.GetComponentInParent<PlayerHealth>() != null) continue;
            if (hit.collider.name == "WardPane" || (found && hit.distance >= nearest.distance)) continue;
            nearest = hit;
            found = true;
        }
        return found;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
