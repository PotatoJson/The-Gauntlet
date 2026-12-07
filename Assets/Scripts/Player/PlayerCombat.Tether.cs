using System.Collections;
using UnityEngine;

/// <summary>
/// The Tether gauntlet: its hand doesn't punch. Held, it aims a chain (slowed, with the bow's crosshair), reaching further
/// the longer it's held and costing stamina as it does; let go, the chain flies. A light enemy caught is pulled in and
/// stunned; the player goes to a heavy one or a boss instead. It does no damage of its own. Its element changes the catch.
/// </summary>
public partial class PlayerCombat
{
    [Header("Tether Gauntlet")]
    [SerializeField] private LineRenderer _tetherChain;
    [Tooltip("Burst: on the enemy caught")]
    [SerializeField] private ElementFx[] _tetherFx;
    [Tooltip("At the fist, as the chain bites")]
    [SerializeField] private GameObject _tetherGripFx;
    private const float HookSpeed = 26f, HookRadius = 0.45f;
    private const float HookReturn = 0.18f, HookRecover = 0.15f;
    private const float HookThrust = 0.2f;                               // the arm going out, before the chain leaves it
    private const float HookMinRange = 5f, HookMaxRange = 16f;
    private const float HookChargeSeconds = 1.2f;                        // to its full reach
    private const float HookTapStamina = 8f, HookChargeStamina = 14f;    // to throw at all; and a second, while it reaches further
    private const float HookLock = 0.16f;                                // caught, held still before the pull
    private const float HookPullSeconds = 0.38f, HookStopShort = 1.8f;
    private const float HookHeavyWeight = 1.5f;                          // heavier than this, or a boss: the player goes to it
    private const float HookStun = 0.8f;
    private const float HookFreeze = 2.2f;                               // Ice
    private const float HookWindScale = 0.6f, HookWindStun = 0.7f;       // Wind: quicker and cheaper, a shorter stun
    private const float HookDamage = 0.5f;                               // of the hand's damage, on any catch (12 or so at the start)
    private const float HookEarthCost = 1.5f, HookEarthDamage = 1f;      // Earth: dearer, and it hurts twice as much
    private const float HookLightningSpeed = 1.6f, HookArcRadius = 6f;   // Lightning: faster, and on to one more

    private const float HookHoldSeconds = 0.3f;                          // held this long, it's aimed; let go sooner, a short throw
    private bool _hooking, _tetherRight, _tetherPressed;
    private float _tetherPressedAt;
    private BowReticle _tetherReticle;

    /// <summary>A chain's being aimed (PlayerBow turns the camera to the aiming view for it).</summary>
    public bool TetherAiming { get; private set; }
    /// <summary>How far towards its full reach, 0 to 1.</summary>
    public float TetherCharge { get; private set; }

    private float TetherScale(ElementType element, float wind, float earth) =>
        element == ElementType.Wind ? wind : element == ElementType.Earth ? earth : 1f;

    private RunTimeGauntlet GauntletOf(bool right) => right ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;

    private void BeginTether(bool right)
    {
        PlayerState state = _stateManager.GetCurrentState();
        if (_tetherPressed || _hooking || (state != PlayerState.Idle && state != PlayerState.Walking && state != PlayerState.Running)) return;
        float cost = HookTapStamina * TetherScale(GauntletOf(right).Element, HookWindScale, HookEarthCost);
        if (_stateManager.IsInCombat)
        {
            if (!_staminaScript.HasEnoughStamina(cost)) return;
            _staminaScript.ConsumeStamina(cost);
        }
        _tetherPressed = true;
        _tetherPressedAt = PlayerClock.time;
        _tetherRight = right;
        TetherCharge = 0f;
    }

    private void TickTether()
    {
        if (_tetherPressed)
        {
            PlayerState state = _stateManager.GetCurrentState();
            if (state != PlayerState.Idle && state != PlayerState.Walking && state != PlayerState.Running) { _tetherPressed = false; EndTetherAim(); }
        }
        // Held on: it's being aimed (a tap never is, and throws short).
        if (_tetherPressed && !TetherAiming && PlayerClock.time - _tetherPressedAt >= HookHoldSeconds)
        {
            TetherAiming = true;
            if (_castLayer < 0) _castLayer = _animator.GetLayerIndex("Cast");
            _animator.CrossFadeInFixedTime("Tether_Aim_" + (_tetherRight ? "R" : "L"), 0.1f, _castLayer, 0f);
        }
        if (TetherAiming)
        {
            ElementType element = GauntletOf(_tetherRight).Element;
            if (TetherCharge < 1f)
            {
                float drain = HookChargeStamina * TetherScale(element, HookWindScale, HookEarthCost) * PlayerClock.deltaTime;
                bool paid = !_stateManager.IsInCombat || _staminaScript.HasEnoughStamina(drain);
                if (paid)
                {
                    if (_stateManager.IsInCombat) _staminaScript.ConsumeStamina(drain);
                    TetherCharge = Mathf.Min(1f, TetherCharge + PlayerClock.deltaTime / (HookChargeSeconds * TetherScale(element, HookWindScale, 1f)));
                }
            }
            _movement.Aiming = true;                              // slowed, and no sprinting
        }
        // The arm's the chain's, aiming and throwing; his legs are his own, and he faces the camera's way.
        if (TetherAiming || _hooking) _castLayerUntil = PlayerClock.time + 0.15f;

        if (_tetherReticle == null)
        {
            if (!TetherAiming) return;
            _tetherReticle = BowReticle.Create();
        }
        PlayerCamera cam = PlayerCamera.Instance;
        Vector3 screen = Vector3.zero;
        bool locked = cam != null && cam.LockOnPoint(out _, out screen);
        _tetherReticle.Place(locked ? (Vector2?)new Vector2(screen.x, screen.y) : null);
        RunTimeGauntlet worn = _statsManager.WornStyle(GauntletStyle.Tether);
        _tetherReticle.Set(TetherAiming && Time.timeScale > 0f, TetherCharge, worn != null ? worn.BaseGauntlet.TrimColour : Color.white, locked);
    }

    private void EndTetherAim()
    {
        TetherAiming = false;
        _movement.Aiming = TryGetComponent(out PlayerBow bow) && bow.IsActive;
    }

    private void ThrowHook()
    {
        bool right = _tetherRight;
        float range = TetherAiming ? Mathf.Lerp(HookMinRange, HookMaxRange, TetherCharge) : HookMinRange;
        _tetherPressed = false;
        EndTetherAim();
        if (_hooking) return;
        StartCoroutine(Hook(right, range));
    }

    // Where the crosshair points: the locked-on enemy, or whatever's under the middle of the screen.
    private Vector3 HookAim(Vector3 from, float range)
    {
        if (LockTarget != null && PlayerCamera.Instance.LockOnPoint(out Vector3 mid, out _)) return (mid - from).normalized;
        Camera view = Camera.main;
        if (view == null) return transform.forward;
        Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float along = Vector3.Dot(from - ray.origin, ray.direction);
        return (ray.origin + ray.direction * (along + range) - from).normalized;
    }

    private IEnumerator Hook(bool right, float range)
    {
        _hooking = true;
        HitboxController fist = right ? _rightHitbox : _leftHitbox;
        RunTimeGauntlet gauntlet = GauntletOf(right);
        ElementType element = gauntlet != null ? gauntlet.Element : ElementType.Physical;
        ElementFx fx = Fx(_tetherFx, element);

        Vector3 from = fist.transform.position;
        Vector3 dir = HookAim(from, range);
        Vector3 flat = Vector3.ProjectOnPlane(dir, Vector3.up);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

        if (_castLayer < 0) _castLayer = _animator.GetLayerIndex("Cast");
        _animator.CrossFadeInFixedTime("Tether_Throw_" + (right ? "R" : "L"), 0.06f, _castLayer, 0f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Tether_Throw", from);
        for (float t = 0f; t < HookThrust && Hooked(); t += PlayerClock.deltaTime) yield return null; // the arm goes out first
        from = fist.transform.position;
        float width = _tetherChain != null ? _tetherChain.widthMultiplier : 0f;
        if (_tetherChain != null)
        {
            Color trim = gauntlet != null && gauntlet.BaseGauntlet != null ? gauntlet.BaseGauntlet.TrimColour : Color.white;
            if (element != ElementType.Physical) trim = Color.Lerp(trim, PlayerBow.Colour(element), 0.6f);
            _tetherChain.startColor = Color.Lerp(trim, Color.white, 0.4f);
            _tetherChain.endColor = trim;
            _tetherChain.positionCount = 2;
            _tetherChain.enabled = true;
        }

        // Out, until it catches an enemy or a wall, or runs out of chain.
        float speed = HookSpeed * (element == ElementType.Lightning ? HookLightningSpeed : 1f);
        Vector3 tip = from;
        BaseEnemy caught = null;
        for (float out_ = 0f; out_ < range && caught == null && Hooked(); )
        {
            float step = speed * PlayerClock.deltaTime;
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
            // Lightning: on to the nearest other enemy, which comes too.
            BaseEnemy second = null;
            if (element == ElementType.Lightning)
            {
                float best = HookArcRadius;
                foreach (BaseEnemy other in EnemiesAround(caught.transform.position, HookArcRadius))
                {
                    float gap = Vector3.Distance(other.transform.position, caught.transform.position);
                    if (other != caught && gap < best) { best = gap; second = other; }
                }
            }
            Catch(caught, right, element, fx);
            if (second != null) { Catch(second, right, element, fx); Feel(second, HitStrength.Light); }
            if (_tetherChain != null && second != null) _tetherChain.positionCount = 3;

            // The bite, felt: the enemy flashes and the world catches for a beat, the camera's tugged its way, the chain
            // swells, and sparks fly at the fist.
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Tether_Grab", caught.transform.position);
            HitFeel.EnemyHit(caught, HitStrength.Heavy);
            HitFeel.Rumble(0.7f, 1f, 0.22f);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(dir, 0.22f);
            Spawn(_tetherGripFx, fist.transform.position);

            for (float t = 0f; t < HookLock && Hooked(); t += PlayerClock.deltaTime) // held, the chain taut
            {
                if (_tetherChain != null) _tetherChain.widthMultiplier = width * Mathf.Lerp(3f, 1.4f, t / HookLock);
                DrawChain(fist.transform.position, Mid(caught), second);
                yield return null;
            }

            // The yank: hardest at its start.
            bool heavy = Heavy(caught);
            CharacterController body = GetComponent<CharacterController>();
            _animator.CrossFadeInFixedTime("Tether_Pull_" + (right ? "R" : "L"), 0.05f, _castLayer, 0f);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(-dir, 0.15f);
            float done = 0f;
            for (float t = 0f; t < HookPullSeconds && Hooked() && !caught.IsDead(); t += PlayerClock.deltaTime)
            {
                float u = Mathf.Clamp01((t + PlayerClock.deltaTime) / HookPullSeconds);
                float now = 1f - (1f - u) * (1f - u);
                float share = Mathf.Clamp01((now - done) / Mathf.Max(0.001f, 1f - done));
                done = now;
                Vector3 gap = Gap(caught);
                if (heavy) body.Move(gap * share);     // the player goes to it
                else Drag(caught, -gap * share);       // it comes to the player
                if (second != null && !second.IsDead() && !Heavy(second)) Drag(second, -Gap(second) * share);
                DrawChain(fist.transform.position, Mid(caught), second);
                yield return null;
            }
            HitFeel.Rumble(0.4f, 0.4f, 0.1f);
        }
        else
        {
            // Nothing caught: the chain comes back in.
            for (float t = 0f; t < HookReturn && Hooked(); t += PlayerClock.deltaTime)
            {
                DrawChain(fist.transform.position, Vector3.Lerp(tip, fist.transform.position, t / HookReturn));
                yield return null;
            }
        }

        if (_tetherChain != null) { _tetherChain.enabled = false; _tetherChain.widthMultiplier = width; }
        for (float t = 0f; t < HookRecover && Hooked(); t += PlayerClock.deltaTime) yield return null;
        _hooking = false;
    }

    private bool Heavy(BaseEnemy enemy) => enemy.weight > HookHeavyWeight || IsBoss(enemy);

    // How far apart they still are, past arm's length.
    private Vector3 Gap(BaseEnemy enemy)
    {
        Vector3 between = Vector3.ProjectOnPlane(enemy.transform.position - transform.position, Vector3.up);
        return between - between.normalized * HookStopShort;
    }

    // What being caught does to it, by the chain's element.
    private void Catch(BaseEnemy enemy, bool right, ElementType element, ElementFx fx)
    {
        GameObject on = Spawn(fx.Burst, enemy.transform.position, 1f, enemy.transform);
        if (on != null) on.transform.localScale = Vector3.one / Mathf.Max(0.01f, enemy.transform.lossyScale.x); // its own size, whatever the enemy's
        float hand = _statsManager.DamageOf(right);
        var passive = new AttackPassive { Active = true, Element = element, Tier = 1 };
        float stun = HookStun;
        if (element != ElementType.Earth) // Earth's own blow is below
        {
            enemy.TakeDamage(hand * HookDamage);
            if (enemy.IsDead()) return;
        }
        switch (element)
        {
            case ElementType.Fire: // it burns, and isn't stunned
                AttackPassiveEffects.OnHit(passive, enemy, Mathf.RoundToInt(hand), CombatInput.Light, this);
                stun = 0f;
                break;
            case ElementType.Ice:
                AttackPassiveEffects.OnHit(passive, enemy, Mathf.RoundToInt(hand), CombatInput.Heavy, this);
                stun = HookFreeze;
                break;
            case ElementType.Wind: stun *= HookWindStun; break;
            case ElementType.Earth:
                enemy.TakeDamage(hand * HookEarthDamage);
                ElementReactions.OnHit(right ? _rightHitbox : _leftHitbox, element, PassiveFor(right), enemy, hand * HookEarthDamage, 1f);
                break;
        }
        // One stun for the hold and what follows: a second, a moment later, would be refused while the first's still on.
        if (!enemy.IsDead() && !Heavy(enemy)) enemy.Seize(HookLock + HookPullSeconds + stun);
    }

    private bool Hooked()
    {
        PlayerState state = _stateManager.GetCurrentState();
        return !_healthScript.IsDead && state != PlayerState.Staggered && state != PlayerState.Trapped;
    }

    private static Vector3 Mid(BaseEnemy enemy) => enemy.transform.position + Vector3.up * 1f;

    private void DrawChain(Vector3 a, Vector3 b, BaseEnemy onTo = null)
    {
        if (_tetherChain == null) return;
        _tetherChain.SetPosition(0, a);
        _tetherChain.SetPosition(1, b);
        if (_tetherChain.positionCount > 2) _tetherChain.SetPosition(2, onTo != null ? Mid(onTo) : b);
    }
}
