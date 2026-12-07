using FMODUnity;
using UnityEngine;

/// <summary>
/// The Guard gauntlet's block and parry (<see cref="GauntletStyle.Guard"/>). Worn on either hand, it takes the roll's
/// button: held, the arms come up and hits do a fraction of their damage; pressed just as a hit lands, the hit is
/// parried, does nothing at all, and the world stops for a second (<see cref="WorldSlow"/>).
///
/// It runs on stamina: raising it costs some and holding it drains more, until it breaks; a parry gives back more than
/// the raise cost. What its gems add to a parry: Attunement bursts with the other gauntlet's element
/// (<see cref="StyleAttunement"/>); an infusion gem builds its own up on everything near; a Spirit Bow that's out answers with a volley at whoever was parried.
///
/// With no fight on, holding the button on the move is still a sprint. PlayerMovement adds this and passes the button on;
/// PlayerHealth asks it about every hit, and grabs ask it through <see cref="PlayerMovement.Evades"/>.
/// </summary>
public class PlayerGuard : MonoBehaviour
{
    private const float DamageThrough = 0.35f;   // what a blocked hit still does (to poise as well)
    private const float ParrySeconds = 0.22f;    // from the guard going up
    private const float ParryRest = 0.5f;        // a guard raised this soon after the last one only blocks (no mashing)
    private const float TapSeconds = 0.3f;       // the least a guard stays up
    private const float AskSeconds = 0.25f;      // a press that couldn't be answered yet waits this long
    private const float SlowSeconds = 1f;
    private const float SafeSeconds = 0.5f;      // after a parry, in the slowed world's time: what was parried can't catch him
    private const float FightRadius = 15f;       // an enemy this near makes it a fight

    // Stamina (the bar holds 100)
    private const float RaiseCost = 10f;
    private const float HoldDrain = 18f;         // per second, once the parry's moment is past
    private const float ParryRefund = 25f;

    // Attunement's burst, on a parry
    private const float BurstRadius = 5f;
    private const float BurstDamage = 1.5f;      // of a punch

    private const string LayerName = "Guard", HoldState = "Guard_Hold", HitState = "Guard_Hit", ParryState = "Guard_Parry";
    private const string BlockSound = "event:/Enemies/Shield_Block";
    private const string ParrySound = "event:/Combat/Impact_Heavy", StopSound = "event:/Gems/Reward_Release";

    private static readonly Color Gold = new Color(1f, 0.82f, 0.4f);

    private PlayerManager _state;
    private PlayerStatsManager _stats;
    private PlayerHealth _health;
    private AnimationBridge _animation;
    private CharacterController _controller;
    private PlayerStamina _stamina;
    private Animator _animator;
    private int _layer = -1;
    private float _weight;

    private static readonly System.Collections.Generic.HashSet<GauntletStyle> _taught = new(); // shown once each time the game's run
    private float _hintUntil = -1f;      // real time
    private GauntletStyle _hintFor;

    private bool _held;                  // the button, as a guard (not a sprint)
    private float _askedAt = -10f;
    private float _raisedAt = -10f;
    private bool _canParry;
    private float _parriedAt = -10f;     // the world's time
    private float _flourishUntil = -10f; // the parry's own swing of the arms plays on after the guard is down

    /// <summary>Arms up: hits are blocked.</summary>
    public bool IsUp { get; private set; }

    public bool Worn => _stats.WornStyle(GauntletStyle.Guard) != null;

    /// <summary>The button is down for a guard, so it isn't a sprint.</summary>
    public bool Held => _held;

    private void Awake()
    {
        _state = GetComponent<PlayerManager>();
        _stats = GetComponent<PlayerStatsManager>();
        _health = GetComponent<PlayerHealth>();
        _animation = GetComponent<AnimationBridge>();
        _controller = GetComponent<CharacterController>();
        _stamina = GetComponent<PlayerStamina>();
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null) _layer = _animator.GetLayerIndex(LayerName);
    }

    private void OnDisable()
    {
        _held = false;
        Lower();
    }

    // ---------------- The button ----------------
    public void Press(bool moving)
    {
        _held = !moving || InFight();
        if (_held) _askedAt = PlayerClock.time;
    }

    public void Release(bool sprinted)
    {
        if (!_held && !sprinted) _askedAt = PlayerClock.time; // a tap on the move, out of a fight
        _held = false;
    }

    private bool InFight()
    {
        if (_state.IsInCombat) return true;
        foreach (BaseEnemy enemy in FindObjectsByType<BaseEnemy>(FindObjectsSortMode.None))
            if (!enemy.IsDead() && (enemy.transform.position - transform.position).sqrMagnitude < FightRadius * FightRadius) return true;
        return false;
    }

    private void Update()
    {
        Teach();

        float now = PlayerClock.time;
        if (IsUp)
        {
            if (now - _raisedAt > TapSeconds) Learned(0);
            if (now - _raisedAt > ParrySeconds) _stamina.ConsumeStamina(HoldDrain * PlayerClock.deltaTime);
            Fx.Strength(_stamina.CurrentStamina / Mathf.Max(1f, _stamina.MaxStamina));
            if (_stamina.CurrentStamina <= 0f) // spent: the arms drop (and he's winded, PlayerVitalsVfx)
            {
                _held = false;
                Fx.Break();
            }
            bool done = !_held && (now - _raisedAt >= TapSeconds || _stamina.CurrentStamina <= 0f);
            if (done || !Worn || _state.GetCurrentState() != PlayerState.Parrying) Lower();
        }
        else if ((_held || now - _askedAt < AskSeconds) && Worn && CanRaise())
        {
            Raise();
        }

        bool arms = IsUp || now < _flourishUntil;
        _weight = Mathf.MoveTowards(_weight, arms ? 1f : 0f, PlayerClock.deltaTime * (arms ? 14f : 6f));
        if (_layer >= 0) _animator.SetLayerWeight(_layer, _weight);
    }

    // What a Guard or Swift gauntlet's buttons do, low on the screen the first time one is worn: the Guard's until he's
    // done both, or a while has passed.
    private void Teach()
    {
        if (_hintUntil >= 0f)
        {
            if (Time.unscaledTime < _hintUntil && _stats.WornStyle(_hintFor) != null) return;
            _hintUntil = -1f;
            KeyHints.Hide();
            return;
        }
        if (!KeyHints.Enabled || Time.timeScale == 0f || (GameplayInputGate.Instance != null && GameplayInputGate.Instance.IsSuspended)) return;
        TeachStyle(GauntletStyle.Guard, 25f, ("Roll", "Meta_Guard_Block"), ("Roll", "Meta_Guard_Parry"));
        TeachStyle(GauntletStyle.Swift, 15f, ("LightAttack", SwiftHand(_stats.SecondaryGauntlet) ? "Meta_Swift_Jab" : "Meta_Swift_PunchL"),
            ("HeavyAttack", SwiftHand(_stats.PrimaryGauntlet) ? "Meta_Swift_Cross" : "Meta_Swift_PunchR"), ("Roll", "Meta_Swift_Step"));
        TeachStyle(GauntletStyle.Siege, 15f, (ButtonOf(GauntletStyle.Siege), "Meta_Siege_Charge"));
        TeachStyle(GauntletStyle.Tether, 15f, (ButtonOf(GauntletStyle.Tether), "Meta_Tether_Hook"));
    }

    // The attack button of the hand wearing this style: the right hand's is the heavy button.
    private string ButtonOf(GauntletStyle style) =>
        _stats.PrimaryGauntlet != null && _stats.PrimaryGauntlet.BaseGauntlet != null && _stats.PrimaryGauntlet.BaseGauntlet.Style == style
            ? "HeavyAttack" : "LightAttack";

    private static bool SwiftHand(RunTimeGauntlet gauntlet) =>
        gauntlet != null && gauntlet.BaseGauntlet != null && gauntlet.BaseGauntlet.Style == GauntletStyle.Swift;

    private void TeachStyle(GauntletStyle style, float seconds, params (string action, string words)[] rows)
    {
        if (_hintUntil >= 0f || _stats.WornStyle(style) == null || !_taught.Add(style)) return;
        _learned[0] = _learned[1] = false;
        _hintFor = style;
        _hintUntil = Time.unscaledTime + seconds;
        KeyHints.Show(System.Array.ConvertAll(rows, r => new KeyHints.Row { Action = r.action, Label = MetaUi.L(r.words) }));
    }

    private readonly bool[] _learned = new bool[2];

    private void Learned(int row)
    {
        if (_hintUntil < 0f || _hintFor != GauntletStyle.Guard || _learned[row]) return;
        _learned[row] = true;
        KeyHints.Tick(row);
        if (_learned[0] && _learned[1]) _hintUntil = Mathf.Min(_hintUntil, Time.unscaledTime + 1.5f);
    }

    // When a roll could have been: standing, walking or running, in an attack's cancel window, or getting up.
    private bool CanRaise()
    {
        if (GameplayInputGate.Instance != null && GameplayInputGate.Instance.IsSuspended) return false;
        if (!_controller.enabled || !_controller.isGrounded || _stamina.CurrentStamina < RaiseCost) return false;
        switch (_state.GetCurrentState())
        {
            case PlayerState.Idle:
            case PlayerState.Walking:
            case PlayerState.Running: return true;
            case PlayerState.Attacking: return _state.CanCancelAttack;
            case PlayerState.Staggered: return _state.CanRoll;
            default: return false;
        }
    }

    private void Raise()
    {
        float now = PlayerClock.time;
        _canParry = now - _raisedAt >= ParryRest;
        _raisedAt = now;
        _askedAt = _flourishUntil = -10f;
        IsUp = true;

        PlayerState from = _state.GetCurrentState();
        if (from == PlayerState.Attacking) _state.RequestBufferClear = true;
        if (from == PlayerState.Attacking || from == PlayerState.Staggered) _animation.BackToLocomotion();
        _state.CanRoll = false;
        _state.SetPlayerState(PlayerState.Parrying);
        _stamina.ConsumeStamina(RaiseCost);
        Play(HoldState, 0.06f);
        Fx.Raise();
    }

    private void Lower()
    {
        if (!IsUp) return;
        IsUp = false;
        if (_fx != null) _fx.Lower();
        if (_state.GetCurrentState() == PlayerState.Parrying) _state.SetPlayerState(PlayerState.Idle);
    }

    // ---------------- Hits ----------------
    /// <summary>True if this hit or grab is turned aside: it does nothing, and the world stops.</summary>
    public bool TryParry(GameObject attacker)
    {
        if (Time.time - _parriedAt < SafeSeconds) return true; // the rest of what was parried
        if (!IsUp || !_canParry || PlayerClock.time - _raisedAt > ParrySeconds) return false;

        Learned(1);
        _parriedAt = Time.time;
        _held = false; // his hands are free to hit back
        Face(attacker);
        _flourishUntil = PlayerClock.time + 0.3f;
        Play(ParryState, 0.03f);
        Lower();
        _raisedAt = -10f; // and the next guard may parry at once

        _stamina.RestoreStamina(ParryRefund);
        WorldSlow.Begin(SlowSeconds, _health);
        RunTimeGauntlet guard = _stats.WornStyle(GauntletStyle.Guard);
        if (guard != null && guard.InfusionTier > 0) Infuse(guard);
        if (guard != null && guard.ActiveSkillGem != null && guard.ActiveSkillGem.IsPassive)
            StyleAttunement.Burst(_health, transform.position, BurstRadius, _stats.OtherElement(guard), guard.ActiveSkillTier,
                _stats.DamageOf(guard == _stats.PrimaryGauntlet) * BurstDamage, this);
        if (guard != null && TryGetComponent(out PlayerBow bow)) bow.Riposte(guard == _stats.SecondaryGauntlet, attacker);

        Vector3 at = Hands;
        RuntimeManager.PlayOneShot(ParrySound, at);
        RuntimeManager.PlayOneShot(StopSound, at);
        Fx.Parry(at, attacker != null ? attacker.transform.position : transform.position + transform.forward, SlowSeconds);
        ReactionPopup.Show(at + Vector3.up * 0.9f, MetaUi.L("Meta_Parry"), Gold, 0.55f);
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(-transform.forward, 0.16f);
        HitFeel.Rumble(0.5f, 0.9f, 0.18f);
        SteamAchievements.Unlock(SteamAchievements.Parry);
        return true;
    }

    // An infusion gem: the parry builds its element up on everything near, as a heavy of that hand's would on one.
    private void Infuse(RunTimeGauntlet guard)
    {
        PlayerCombat combat = GetComponent<PlayerCombat>();
        bool right = guard == _stats.PrimaryGauntlet;
        float radius = BurstRadius + 0.5f * (guard.InfusionTier - 1);
        HellFx.ElementWave(transform.position, radius, PlayerBow.Colour(guard.Element));
        var caught = new System.Collections.Generic.HashSet<BaseEnemy>();
        foreach (Collider hit in Physics.OverlapSphere(transform.position, radius))
        {
            BaseEnemy enemy = hit.GetComponentInParent<BaseEnemy>();
            if (enemy == null || enemy.IsDead() || !caught.Add(enemy)) continue;
            HellFx.ElementHit(enemy.transform.position + Vector3.up, 1.2f, PlayerBow.Colour(guard.Element), true);
            ElementReactions.OnPunch(right ? combat.RightFist : combat.LeftFist, guard.Element, combat.AttunementFor(right), enemy,
                Mathf.RoundToInt(_stats.DamageOf(right)), true);
        }
    }

    /// <summary>With the guard up, most of a hit that wasn't parried is taken off it. False with it down.</summary>
    public bool Block(GameObject attacker, ref float damage, ref int poise)
    {
        if (!IsUp) return false;
        damage *= DamageThrough;
        poise = Mathf.RoundToInt(poise * DamageThrough);
        Face(attacker);
        Play(HitState, 0.02f);
        RuntimeManager.PlayOneShot(BlockSound, Hands);
        Fx.Block(attacker != null ? attacker.transform.position : transform.position + transform.forward);
        return true;
    }

    private GuardFx _fx;
    private GuardFx Fx => _fx != null ? _fx : _fx = GuardFx.For(transform);

    private Vector3 Hands => transform.position + Vector3.up * 0.4f + transform.forward * 0.5f;

    private void Face(GameObject attacker)
    {
        if (attacker == null) return;
        Vector3 to = Vector3.ProjectOnPlane(attacker.transform.position - transform.position, Vector3.up);
        if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
    }

    private void Play(string state, float fade)
    {
        if (_layer >= 0) _animator.CrossFadeInFixedTime(state, fade, _layer, 0f);
    }
}
