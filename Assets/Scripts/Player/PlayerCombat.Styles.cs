using System.Collections;
using UnityEngine;

/// <summary>
/// The gauntlets that change only the hand they're on (<see cref="GauntletStyle"/>): Siege, Tether, Conduit, Comet and
/// Bloodbound. Guard and Swift live in PlayerGuard and the rest of PlayerCombat.
/// </summary>
public partial class PlayerCombat
{
    // Siege: every press charges, which nothing breaks; a strong enough one sends out a shockwave.
    private const float SiegeChargeScale = 1.4f;  // longer to reach full, for more
    private const float SiegeWaveAt = 0.6f;       // of a full charge
    private const float SiegeWaveShare = 0.5f;    // of the punch, to everything in the wave
    private const float SiegeWaveRadius = 2.5f, SiegeWaveGrowth = 2f;

    // Conduit: weaker punches, mana back on each hit (HitboxController), and its skill goes off twice.
    private const float ConduitDamage = 0.75f;
    private const float ConduitEchoDelay = 0.15f;

    // Comet: as hard as the player was just moving, from standing to a sprint.
    private const float CometSlow = 0.6f, CometFast = 1.7f;
    private const float CometDecay = 6f; // how quickly the speed it remembers runs down, metres a second per second
    private float _cometSpeed;

    // Bloodbound: health for stamina, harder the lower it is (and healing on hits, HitboxController).
    private const float BloodPerStamina = 0.3f;
    private const float BloodRage = 0.6f; // more, at no health left

    // Tether: the heavy throws a chain.
    [Header("Tether Gauntlet")]
    [SerializeField] private LineRenderer _tetherChain;
    private const float HookSpeed = 45f, HookRange = 14f, HookRadius = 0.45f;
    private const float HookPullSeconds = 0.22f, HookStopShort = 1.8f;
    private const float HookHeavyWeight = 1.5f; // heavier than this, or a boss: the player goes to it
    private const float HookDamage = 0.6f, HookStun = 0.6f, HookStamina = 15f;
    private bool _hooking;

    private void TickStyles()
    {
        if (_stateManager.GetCurrentState() != PlayerState.Attacking)
        {
            Vector3 v = _movement.Velocity;
            v.y = 0f;
            _cometSpeed = Mathf.Max(v.magnitude, _cometSpeed - CometDecay * PlayerClock.deltaTime);
        }
        else _cometSpeed = Mathf.Max(0f, _cometSpeed - CometDecay * PlayerClock.deltaTime);
    }

    private float StyleDamage(GauntletStyle style)
    {
        switch (style)
        {
            case GauntletStyle.Conduit: return ConduitDamage;
            case GauntletStyle.Comet: return Mathf.Lerp(CometSlow, CometFast, Mathf.InverseLerp(0f, _movement.sprintSpeed, _cometSpeed));
            case GauntletStyle.Bloodbound: return 1f + BloodRage * (1f - Mathf.Clamp01(_healthScript.HealthPercentage));
            default: return 1f;
        }
    }

    private void SiegeShockwave(RunTimeGauntlet gauntlet, int damage)
    {
        if (_currentAttackType != CombatInput.Heavy || _swingCharge < SiegeWaveAt) return;
        Vector3 at = transform.position + transform.forward * 1.6f;
        StyleAttunement.Burst(_healthScript, at, SiegeWaveRadius + SiegeWaveGrowth * _swingCharge, gauntlet.Element, 1, damage * SiegeWaveShare, this);
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.forward, 0.2f);
        HitFeel.Rumble(0.6f, 0.8f, 0.18f);
    }

    /// <summary>A Bloodbound hand's punch: paid in health. True if it was one.</summary>
    private bool PaysInBlood(AttackNode node)
    {
        if (node.StrikingHand == StrikeHand.Both || StyleOf(node.StrikingHand == StrikeHand.Right) != GauntletStyle.Bloodbound) return false;
        _healthScript.Spend(node.StaminaCost * BloodPerStamina);
        return true;
    }

    // ---- Conduit
    private bool _echoing;

    private void QueueConduitEcho()
    {
        RunTimeGauntlet gauntlet = _currentlyCastingGauntlet;
        if (_echoing || gauntlet == null || gauntlet.BaseGauntlet == null || gauntlet.BaseGauntlet.Style != GauntletStyle.Conduit) return;
        StartCoroutine(Echo(gauntlet, _currentSpawnPoint, _castingRight));
    }

    private IEnumerator Echo(RunTimeGauntlet gauntlet, Transform spawn, bool right)
    {
        yield return new WaitForSeconds(ConduitEchoDelay);
        if (_healthScript.IsDead || IsStaggered) yield break;

        // Whatever cast is under way keeps its own.
        RunTimeGauntlet wasGauntlet = _currentlyCastingGauntlet;
        Transform wasSpawn = _currentSpawnPoint;
        bool wasRight = _castingRight;
        _currentlyCastingGauntlet = gauntlet;
        _currentSpawnPoint = spawn;
        _castingRight = right;
        _echoing = true;
        ExecuteSkillSpawn();
        _echoing = false;
        _currentlyCastingGauntlet = wasGauntlet;
        _currentSpawnPoint = wasSpawn;
        _castingRight = wasRight;
    }

    // ---- Tether
    private void ThrowHook(bool right)
    {
        if (_hooking) return;
        if (_stateManager.IsInCombat)
        {
            if (!_staminaScript.HasEnoughStamina(HookStamina)) { ConsumeBuffer(); return; }
            _staminaScript.ConsumeStamina(HookStamina);
        }
        ConsumeBuffer();
        _isHoldingHeavy = _heavyHand = false;
        StartCoroutine(Hook(right));
    }

    private IEnumerator Hook(bool right)
    {
        _hooking = true;
        HitboxController fist = right ? _rightHitbox : _leftHitbox;
        RunTimeGauntlet gauntlet = right ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;

        // Where to: the lock-on reticle's point, or the way the camera looks at hand height.
        Vector3 from = fist.transform.position;
        Vector3 dir;
        if (LockTarget != null && PlayerCamera.Instance.LockOnPoint(out Vector3 mid, out _)) dir = (mid - from).normalized;
        else dir = FireAim();
        Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

        _currentAttackNode = null;
        _stateManager.CarryMomentum = false;
        _stateManager.CanCancelAttack = false;
        _stateManager.SetPlayerState(PlayerState.Attacking);
        _comboQueued = true; // the throw clip's EndAttack mustn't end this
        _animator.CrossFadeInFixedTime("Fire_PalmThrow_" + (right ? "R" : "L"), 0.08f, 0, 0f);
        if (_tetherChain != null)
        {
            Color trim = gauntlet != null && gauntlet.BaseGauntlet != null ? gauntlet.BaseGauntlet.TrimColour : Color.white;
            _tetherChain.startColor = Color.Lerp(trim, Color.white, 0.4f);
            _tetherChain.endColor = trim;
            _tetherChain.enabled = true;
        }

        // Out, until it catches an enemy or a wall, or runs out of chain.
        Vector3 tip = from;
        BaseEnemy caught = null;
        for (float out_ = 0f; out_ < HookRange && caught == null && Hooked(); )
        {
            float step = HookSpeed * PlayerClock.deltaTime;
            bool wall = false;
            foreach (RaycastHit hit in Physics.SphereCastAll(tip, HookRadius, dir, step, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.root == transform.root) continue;
                BaseEnemy enemy = hit.collider.GetComponentInParent<BaseEnemy>();
                if (enemy != null && !enemy.IsDead()) { caught = enemy; break; }
                if (enemy == null && !hit.collider.isTrigger) wall = true;
            }
            if (wall && caught == null) break;
            tip += dir * step;
            out_ += step;
            DrawChain(fist.transform.position, caught != null ? Mid(caught) : tip);
            yield return null;
        }

        if (caught != null && Hooked())
        {
            float damage = _statsManager.DamageOf(right) * HookDamage;
            bool heavy = caught.weight > HookHeavyWeight || caught is DemonBoss || caught is HellLord || caught is InkShadow;
            if (!heavy) caught.ApplyStun(HookStun);
            caught.TakeDamage(damage);
            ElementReactions.OnHit(fist, gauntlet != null ? gauntlet.Element : ElementType.Physical, PassiveFor(right), caught, damage, 1f);

            UnityEngine.AI.NavMeshAgent agent = caught.GetComponent<UnityEngine.AI.NavMeshAgent>();
            CharacterController body = GetComponent<CharacterController>();
            for (float t = 0f; t < HookPullSeconds && Hooked() && !caught.IsDead(); t += PlayerClock.deltaTime)
            {
                float share = Mathf.Min(1f, PlayerClock.deltaTime / Mathf.Max(0.01f, HookPullSeconds - t));
                Vector3 between = Vector3.ProjectOnPlane(caught.transform.position - transform.position, Vector3.up);
                Vector3 gap = between - between.normalized * HookStopShort; // how far apart they still are, past arm's length
                if (heavy) body.Move(gap * share);                          // the player goes to it
                else if (agent != null && agent.isOnNavMesh)                // it comes to the player
                {
                    agent.nextPosition = caught.transform.position - gap * share;
                    caught.transform.position = agent.nextPosition;
                }
                DrawChain(fist.transform.position, Mid(caught));
                yield return null;
            }
        }

        if (_tetherChain != null) _tetherChain.enabled = false;
        _hooking = false;
        if (_currentAttackNode == null)
        {
            _comboQueued = _canCombo = false;
            _stateManager.CanCancelAttack = false;
            if (_stateManager.GetCurrentState() == PlayerState.Attacking) _stateManager.SetPlayerState(PlayerState.Idle);
        }
    }

    private bool Hooked()
    {
        PlayerState state = _stateManager.GetCurrentState();
        return !_healthScript.IsDead && state != PlayerState.Staggered && state != PlayerState.Trapped;
    }

    private static Vector3 Mid(BaseEnemy enemy) => enemy.transform.position + Vector3.up * 1f;

    private void DrawChain(Vector3 a, Vector3 b)
    {
        if (_tetherChain == null) return;
        _tetherChain.SetPosition(0, a);
        _tetherChain.SetPosition(1, b);
    }
}
