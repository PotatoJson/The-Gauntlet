using UnityEngine;

/// <summary>
/// The Spirit Bow skill gem. Socketed in a gauntlet, that gauntlet's skill key (Q left, E right) toggles a bow of its
/// element, drawn from the gauntlet: left click fires quick arrows, holding right click draws a strong arrow that
/// pierces. While a bow is out the player strafes at a walk (no sprint), can still roll, and pays mana every second.
///
/// One bow out: every arrow is that gauntlet's element. Both gauntlets with the gem and both out: the bow is two-toned
/// (top half one element, bottom half the other) and the arrows alternate between them, the way punches alternate
/// fists, so the pair's element reaction still happens at range. Each arrow counts as its gauntlet's fist for
/// reactions and brings that gauntlet's Attunement with it.
/// </summary>
[DefaultExecutionOrder(100)] // after the camera moves (PlayerMovement.LateUpdate), so the reticle is placed on this frame's view
public class PlayerBow : MonoBehaviour
{
    // Mana
    private const float DrainPerBow = 6f;         // per second, for each bow out
    private const float ManaToDraw = 10f;         // the least it takes to bring a bow out

    // Shots, as multiples of the punch damage (PlayerStatsManager.DamageOf that hand)
    private const float QuickDamage = 0.6f;
    // A bow drawn from a Swift gauntlet: faster quick shots, and no drawn shot (it has no heavy attack).
    private float QuickCooldown => Swift ? 0.22f : 0.35f;    // from the click (the quick draw is inside it)
    private float QuickDrawTime => Swift ? 0.12f : 0.2f;     // a quick shot still pulls the string back before it's loosed...
    private const float QuickDrawPull = 0.6f;     // ... this far
    private const float QuickSpeed = 38f;
    private const float ChargeSeconds = 0.9f;     // to full draw
    private const float MinDraw = 0.35f;          // released before this much draw, nothing is loosed (no tap-spam)
    private const float ChargedMaxDamage = 2.5f;  // at full draw; a part-drawn shot scales down to a quick shot's damage
    private const float ChargedCooldown = 0.6f;   // after a drawn shot, before the next can be drawn
    private const float ChargedSpeed = 55f;
    private const float Range = 40f;
    private const float MinAimReach = 2f;         // the crosshair's point is taken at least this far past him
    private const float ShoulderHeight = 0.4f;    // above his origin (which is at his middle)

    private const float RaiseHold = 0.6f;         // seconds the bow stays up after a shot before it's lowered again

    // Sounds
    private const string DrawSound = "event:/Bow/Bow_Draw";
    private const string ReleaseSound = "event:/Bow/Bow_Release";

    private const string LayerName = "Bow";
    private const string AimState = "Bow_Aim", ShootState = "Bow_Shoot"; // playing Bow_Draw (by DrawParam) and Bow_Loose
    private static readonly int DrawParam = Animator.StringToHash("BowDraw");

    private PlayerCombat _combat;
    private PlayerMovement _movement;
    private PlayerManager _state;
    private PlayerMana _mana;
    private PlayerStatsManager _stats;
    private Animator _animator;
    private int _layer = -1;
    private float _layerWeight;   // how far the bow is raised to aim (0 = carried at his side)
    private float _shown;         // 0 while the arms are busy with something else (a potion, a roll)

    private bool _leftOut, _rightOut;
    private bool _nextIsLeft;
    private float _nextShot;
    private float _chargeStart = -1f;

    private SpiritBowVisual _visual;
    private BowReticle _reticle;
    private BowStance _stance;
    private bool _fullDrawCued;
    private float _released = -10f;   // when the last arrow was loosed
    private Vector3 _aimDirection;
    private FMOD.Studio.EventInstance _drawSound;

    private float _quickStart = -1f;  // when a quick shot's draw began (-1: none under way)

    private float Draw => IsCharging ? Mathf.Clamp01((PlayerClock.time - _chargeStart) / ChargeSeconds)
                        : _quickStart >= 0f ? Mathf.Clamp01((PlayerClock.time - _quickStart) / QuickDrawTime) * QuickDrawPull : 0f;

    public bool IsActive => _leftOut || _rightOut;
    public bool IsCharging => _chargeStart >= 0f;

    private void Awake()
    {
        _combat = GetComponent<PlayerCombat>();
        _movement = GetComponent<PlayerMovement>();
        _state = GetComponent<PlayerManager>();
        _mana = GetComponent<PlayerMana>();
        _stats = GetComponent<PlayerStatsManager>();
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null)
        {
            _layer = _animator.GetLayerIndex(LayerName);
            _stance = _animator.GetComponent<BowStance>();
            if (_stance == null) _stance = _animator.gameObject.AddComponent<BowStance>();
        }
    }

    /// <summary>Q / E with the bow gem in that gauntlet: its bow comes out, or goes away.</summary>
    public void Toggle(bool left)
    {
        bool turningOn = left ? !_leftOut : !_rightOut;
        if (turningOn && (_mana == null || _mana.CurrentMana < ManaToDraw))
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/UI/UI_Error"); // not enough mana
            return;
        }

        if (left) _leftOut = turningOn; else _rightOut = turningOn;
        FMODUnity.RuntimeManager.PlayOneShot(turningOn ? SkillSound(ElementOf(left)) : "event:/UI/UI_Back", transform.position);
        Refresh();
    }

    public void PutAway()
    {
        _leftOut = _rightOut = false;
        Refresh();
    }

    private void Refresh()
    {
        if (!IsActive) { _chargeStart = _quickStart = -1f; StopDrawSound(); }
        if (_movement != null) _movement.Aiming = IsActive;

        if (IsActive)
        {
            if (_visual == null) _visual = new GameObject("Spirit Bow").AddComponent<SpiritBowVisual>();
            ElementType top = _rightOut ? ElementOf(false) : ElementOf(true);
            ElementType bottom = _leftOut ? ElementOf(true) : ElementOf(false);
            _visual.Show(_animator, transform, Colour(top), Colour(bottom));
            if (_layer >= 0) _animator.CrossFadeInFixedTime(AimState, 0.15f, _layer);
        }
        else if (_visual != null)
        {
            Destroy(_visual.gameObject);
            _visual = null;
        }
    }

    private void Update()
    {
        if (IsActive)
        {
            // The gem taken out of a gauntlet (or the gauntlet swapped) puts that bow away.
            if (_leftOut && !HasBowGem(true)) { _leftOut = false; Refresh(); }
            if (_rightOut && !HasBowGem(false)) { _rightOut = false; Refresh(); }
        }

        if (IsActive && Time.timeScale > 0f)
        {
            int bows = (_leftOut ? 1 : 0) + (_rightOut ? 1 : 0);
            _mana.ConsumeMana(DrainPerBow * bows * PlayerClock.deltaTime);
            if (_mana.CurrentMana <= 0f) PutAway();
        }

        // Carried in the left hand at his side; raised to aim while drawing and for a moment after a shot.
        // Put away for anything that needs the arms (a potion, a stagger, a roll).
        bool armsFree = IsActive && CanAct();
        // A quick shot: drawn, then loosed (dropped if the arms are needed for something else meanwhile).
        if (_quickStart >= 0f)
        {
            if (!armsFree) _quickStart = -1f;
            else if (PlayerClock.time - _quickStart >= QuickDrawTime) { _quickStart = -1f; Fire(QuickDamage, QuickSpeed, false, 1f); }
        }

        bool raised = armsFree && (IsCharging || _quickStart >= 0f || PlayerClock.time - _released < RaiseHold);
        _shown = Mathf.MoveTowards(_shown, armsFree ? 1f : 0f, PlayerClock.deltaTime * 8f);
        _layerWeight = Mathf.MoveTowards(_layerWeight, raised ? 1f : 0f, PlayerClock.deltaTime * (raised ? 9f : 4f));
        if (_layer >= 0) _animator.SetLayerWeight(_layer, _layerWeight);
        if (_visual != null) _visual.SetDrawn(Draw, _shown, _layerWeight);

        // The draw clip follows the draw; the stance turns him side-on while the bow is up.
        if (_layer >= 0) _animator.SetFloat(DrawParam, Draw);
        if (_stance != null) _stance.Raise = IsActive && _visual != null ? _layerWeight : 0f;

        // Over the right shoulder while a bow is out, and a little zoom as a shot is drawn.
        if (PlayerCamera.Instance != null)
        {
            bool tether = TryGetComponent(out PlayerCombat combat) && combat.TetherAiming; // a chain being aimed looks down the same view
            PlayerCamera.Instance.AimTarget = IsActive || tether ? 1f : 0f;
            PlayerCamera.Instance.DrawTarget = tether ? combat.TetherCharge : Draw;
        }

        UpdateCharge();
        _armsFree = armsFree;

        // Standing still, he still turns to where the camera aims.
        if (IsActive && CanAct() && _movement.enabled && Camera.main != null)
        {
            Vector3 aim = Camera.main.transform.forward;
            aim.y = 0f;
            if (aim.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aim), 12f * PlayerClock.deltaTime);
        }
    }

    private bool _armsFree;

    private void LateUpdate() => UpdateReticle(_armsFree);

    private void OnDisable() => PutAway();

    private bool CanAct()
    {
        PlayerState state = _state.GetCurrentState();
        return state == PlayerState.Idle || state == PlayerState.Walking || state == PlayerState.Attacking;
    }

    // ---------------- Shooting ----------------
    public void QuickShot()
    {
        if (!IsActive || IsCharging || _quickStart >= 0f || PlayerClock.time < _nextShot || !CanAct()) return;
        _nextShot = PlayerClock.time + QuickCooldown;
        _quickStart = PlayerClock.time; // loosed by Update once drawn
    }

    public void BeginCharge()
    {
        if (Swift) { QuickShot(); return; }
        if (!IsActive || !CanAct() || PlayerClock.time < _nextShot) return;
        _chargeStart = PlayerClock.time;
        _fullDrawCued = false;
        StopDrawSound();
        _drawSound = FMODUnity.RuntimeManager.CreateInstance(DrawSound);
        _drawSound.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(transform.position));
        _drawSound.start();
    }

    public void ReleaseCharge()
    {
        if (!IsCharging) return;
        float draw = Draw;
        _chargeStart = -1f;
        StopDrawSound();
        if (!IsActive || !CanAct()) return;
        if (draw < MinDraw) return; // let go too soon: the arrow is dropped, not loosed
        _nextShot = PlayerClock.time + ChargedCooldown;
        float power = Mathf.InverseLerp(MinDraw, 1f, draw);
        Fire(Mathf.Lerp(QuickDamage, ChargedMaxDamage, power), ChargedSpeed, draw >= 0.99f, 1f + draw * 0.6f);
    }

    private void Fire(float damageScale, float speed, bool pierce, float size)
    {
        // Which gauntlet looses this one: the only bow out, or each in turn when both are.
        bool left = _leftOut && _rightOut ? (_nextIsLeft = !_nextIsLeft) : _leftOut;
        ElementType element = ElementOf(left);
        HitboxController fist = left ? _combat.LeftFist : _combat.RightFist;
        AttackPassive attunement = _combat.AttunementFor(!left);
        int damage = Mathf.Max(1, Mathf.RoundToInt(_stats.DamageOf(!left) * damageScale));

        Vector3 from = _visual != null ? _visual.Nock : transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;
        Vector3 direction = Aim(from);
        _released = PlayerClock.time;
        PlayerArrow.Shoot(this, from, direction, speed, Range / speed, damage, element, Colour(element), fist, attunement, pierce, size);

        if (_layer >= 0) _animator.CrossFadeInFixedTime(ShootState, 0.05f, _layer); // from the carry, this raises the bow into it
        if (_visual != null) _visual.Loose();
        FMODUnity.RuntimeManager.PlayOneShot(ReleaseSound, from);
    }

    private const int RiposteArrows = 3;
    private const float RiposteDamage = 1f, RiposteFan = 7f;

    /// <summary>A Guard gauntlet with its bow out, at a parry: a volley of piercing arrows at whoever was parried, free.</summary>
    public void Riposte(bool left, GameObject attacker)
    {
        if (!(left ? _leftOut : _rightOut)) return;
        ElementType element = ElementOf(left);
        HitboxController fist = left ? _combat.LeftFist : _combat.RightFist;
        Vector3 from = transform.position + Vector3.up * ShoulderHeight + transform.forward * 0.7f;
        Vector3 to = attacker != null ? Centre(attacker.transform) - from : transform.forward;
        int damage = Mathf.Max(1, Mathf.RoundToInt(_stats.DamageOf(!left) * RiposteDamage));
        for (int i = 0; i < RiposteArrows; i++)
        {
            Vector3 direction = Quaternion.AngleAxis((i - (RiposteArrows - 1) * 0.5f) * RiposteFan, Vector3.up) * to.normalized;
            PlayerArrow.Shoot(this, from, direction, ChargedSpeed, Range / ChargedSpeed, damage, element, Colour(element), fist,
                _combat.AttunementFor(!left), true, 1.3f);
        }
        FMODUnity.RuntimeManager.PlayOneShot(ReleaseSound, from);
    }

    private bool Swift => (_leftOut && Style(true) == GauntletStyle.Swift) || (_rightOut && Style(false) == GauntletStyle.Swift);

    private GauntletStyle Style(bool left)
    {
        RunTimeGauntlet g = Gauntlet(left);
        return g != null && g.BaseGauntlet != null ? g.BaseGauntlet.Style : GauntletStyle.Normal;
    }

    private void StopDrawSound()
    {
        if (!_drawSound.isValid()) return;
        _drawSound.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        _drawSound.release();
        _drawSound.clearHandle();
    }

    // Locked on: at the locked-on enemy (the reticle sits on it). Otherwise straight at whatever is under the reticle
    // in the middle of the screen, with no help at all: the arrow goes exactly where you point.
    private Vector3 Aim(Vector3 from) => (Target() - from).normalized;

    private Vector3 Target() =>
        PlayerCamera.Instance != null && PlayerCamera.Instance.LockOnPoint(out Vector3 locked, out _) ? locked : AimPoint(out _);

    // The first thing (not the player) under the middle of the screen, or a point far off along that line.
    private Vector3 AimPoint(out BaseEnemy enemy)
    {
        enemy = null;
        Camera view = Camera.main;
        if (view == null) return transform.position + transform.forward * Range;

        Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        RaycastHit[] hits = Physics.RaycastAll(ray, Range + 10f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        // Nothing between the camera and him counts (a pillar the camera is behind), and anything hard up against him
        // is aimed at from a little way down the same line: a point a hand's width from the bow would swing the aim
        // (and the stance turning to it) round and round with every twitch.
        float along = Vector3.Dot(transform.position - ray.origin, ray.direction);
        float nearest = along + MinAimReach;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.distance < along) continue;
            BaseEnemy found = hit.collider.GetComponentInParent<BaseEnemy>();
            if (found != null && found.IsDead()) continue;
            enemy = found;
            return ray.origin + ray.direction * Mathf.Max(hit.distance, nearest);
        }
        return ray.origin + ray.direction * Range;
    }

    // ---------------- Charge glow and reticle ----------------
    // Which gauntlet looses the next arrow.
    private bool NextIsLeft() => _leftOut && _rightOut ? !_nextIsLeft : _leftOut;

    // The spirit arrow on the string points along the shot, in the next arrow's colour; full draw is felt as a nudge.
    private void UpdateCharge()
    {
        if (_visual == null) return;
        Vector3 target = Target();
        _aimDirection = (target - _visual.Nock).normalized;
        _visual.SetShot(_aimDirection, Colour(ElementOf(NextIsLeft())));
        // The stance turns to the target as seen from his shoulders, which the turn doesn't move (the bow does).
        if (_stance != null) _stance.Aim = target - (transform.position + Vector3.up * ShoulderHeight);

        if (IsCharging && Draw >= 0.99f && !_fullDrawCued)
        {
            _fullDrawCued = true;
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.forward, 0.04f);
        }
    }

    private void UpdateReticle(bool ready)
    {
        if (_reticle == null)
        {
            if (!IsActive) return;
            _reticle = BowReticle.Create();
        }
        // Locked on, the reticle sits on the lock-on marker (and is always on an enemy); else in the middle.
        // Locked on: exactly where the lock-on marker is drawn (the camera placed it this frame).
        PlayerCamera cam = PlayerCamera.Instance;
        Vector3 screen = Vector3.zero;
        bool locked = cam != null && cam.LockOnPoint(out _, out screen);
        if (locked && cam.lockOnReticle != null && cam.lockOnReticle.activeInHierarchy) screen = cam.lockOnReticle.transform.position;
        bool onEnemy = locked;
        if (ready && !locked) { AimPoint(out BaseEnemy under); onEnemy = under != null; }
        _reticle.Place(locked ? (Vector2?)new Vector2(screen.x, screen.y) : null);
        _reticle.Set(ready && Time.timeScale > 0f, Draw, Colour(ElementOf(NextIsLeft())), onEnemy);
    }

    private void OnDestroy()
    {
        // The camera outlives the player (it carries over between levels): leave it as it was.
        if (PlayerCamera.Instance != null) { PlayerCamera.Instance.AimTarget = 0f; PlayerCamera.Instance.DrawTarget = 0f; }
        if (_reticle != null) Destroy(_reticle.gameObject);
        StopDrawSound();
    }

    private static Vector3 Centre(Transform target)
    {
        Collider body = target.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : target.position + Vector3.up;
    }

    // ---------------- Gauntlets ----------------
    private RunTimeGauntlet Gauntlet(bool left) => left ? _stats.SecondaryGauntlet : _stats.PrimaryGauntlet;

    private bool HasBowGem(bool left)
    {
        RunTimeGauntlet g = Gauntlet(left);
        return g != null && g.ActiveSkillGem != null && g.ActiveSkillGem.Category == SkillCategory.Bow;
    }

    private ElementType ElementOf(bool left)
    {
        RunTimeGauntlet g = Gauntlet(left);
        return g != null ? g.Element : ElementType.Physical;
    }

    private static string SkillSound(ElementType element) =>
        element == ElementType.Physical ? "event:/Skills/Skill_Impact" : "event:/Skills/Skill_" + element;

    public static Color Colour(ElementType element) => element switch
    {
        ElementType.Fire => ElementReactions.FireColour,
        ElementType.Ice => ElementReactions.IceColour,
        ElementType.Lightning => ElementReactions.LightningColour,
        ElementType.Wind => ElementReactions.WindColour,
        ElementType.Earth => ElementReactions.EarthColour,
        _ => new Color(0.85f, 0.85f, 0.95f),
    };
}
