using UnityEngine;
using UnityEngine.InputSystem;

public enum CombatInput
{
    None,
    Light,
    Heavy
}

public partial class PlayerCombat : MonoBehaviour
{
    #region Variables
    [Header("Universal Combo Tree")]
    public AttackNode StartingLightAttack;
    public AttackNode StartingHeavyAttack;
    public AttackNode JumpAttack;
    public AttackNode RunningLightAttack;
    public AttackNode RunningHeavyAttack;
    [Tooltip("A Swift gauntlet's light attack: the left jab. Its next heavy is the right cross, the right hand's")]
    public AttackNode SwiftJab;
    [Tooltip("The other hand's of the jump attack (the right's) and the running attacks (the left's)")]
    public AttackNode JumpAttackLeft, RunningLightRight, RunningHeavyRight;
    [Tooltip("Both buttons together")]
    public AttackNode TwinStrike;

    [Header("References")]
    private PlayerManager _stateManager;
    private Animator _animator;
    private PlayerControls _input;
    private PlayerStatsManager _statsManager;
    private PlayerStamina _staminaScript;
    private PlayerMana _manaScript;
    private PlayerHealth _healthScript;
    private PlayerMovement _movement;
    private const float AttunedStepSeconds = 1f;

    [Header("Physical Hitboxes")]
    [SerializeField] private HitboxController _leftHitbox;
    [SerializeField] private HitboxController _rightHitbox;
    [Space]
    private HitboxController _activeHitbox;

    [Header("Combat Tracking")]
    private AttackNode _currentAttackNode;
    private CombatInput _currentAttackType = CombatInput.None;
    private bool _canCombo = false;
    private bool _comboQueued = false;
    private bool _isHoldingHeavy = false;
    private bool _isCharging = false;
    private bool _isRotationLocked = true;

    private bool _hasPlayedHeavyAudio = false;

    [Header("ChargeSettings")]
    [SerializeField] private float _pullBackSpeed;
    [SerializeField] private float _normHeavyWindUp;
    public float MaxChargeDuration;
    private float _chargeTimer = 0f;

    [Header("Input Buffer Things")]
    public float BufferDuration;
    private CombatInput _currentBuffer = CombatInput.None;
    private float BufferTimer = 0f;

    [Header("Skill Setings")]
    [SerializeField] private Transform _leftSkillSpawnPoint;
    [SerializeField] private Transform _rightSkillSpawnPoint;
    private AnimatorOverrideController _overrideController;
    private PlayerBow _bow;

    /// <summary>The two fists' hitboxes; a bow's arrows count as the fist of the gauntlet that shot them.</summary>
    public HitboxController LeftFist => _leftHitbox;
    public HitboxController RightFist => _rightHitbox;
    /// <summary>The Attunement (passive skill gem) on one gauntlet: right = Primary, left = Secondary.</summary>
    public AttackPassive AttunementFor(bool rightFist) => PassiveFor(rightFist);

    private float _leftSkillCooldownTimer = 0f;
    private float _rightSkillCooldownTimer = 0f;

    public float LeftSkillTimer => _leftSkillCooldownTimer;
    public float RightSkillTimer => _rightSkillCooldownTimer;

    public float LeftMaxCooldown => 5.0f;
    public float RightMaxCooldown => 5.0f;

    private InputAction _leftSkillAction;
    private InputAction _rightSkillAction;

    private RunTimeGauntlet _currentlyCastingGauntlet;
    private Transform _currentSpawnPoint;
    private bool _castingRight;

    [Header("Input Setup")]
    [SerializeField] private InputActionAsset inputAsset;

    private InputActionMap _playerMap;
    private InputAction _lightAttackAction;
    private InputAction _heavyAttackAction;
    private InputAction _healAction;

    #endregion

    #region Setup
    void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        _bow = GetComponent<PlayerBow>();
        if (_bow == null) _bow = gameObject.AddComponent<PlayerBow>();
        _overrideController = new AnimatorOverrideController(_animator.runtimeAnimatorController);
        _animator.runtimeAnimatorController = _overrideController;
        _stateManager = GetComponent<PlayerManager>();
        _statsManager = GetComponent<PlayerStatsManager>();
        _staminaScript = GetComponent<PlayerStamina>();
        _manaScript = GetComponent<PlayerMana>();
        _healthScript = GetComponent<PlayerHealth>();
        _movement = GetComponent<PlayerMovement>();

        _playerMap = inputAsset.FindActionMap("Player");
        _lightAttackAction = _playerMap.FindAction("LightAttack");
        _heavyAttackAction = _playerMap.FindAction("HeavyAttack");
        _healAction = _playerMap.FindAction("Heal");

        _leftSkillAction = _playerMap.FindAction("LeftSkill");
        _rightSkillAction = _playerMap.FindAction("RightSkill");
    }

    private void OnEnable()
    {
        _playerMap.Enable();

        _leftSkillAction.started += OnLeftSkillInput;
        _rightSkillAction.started += OnRightSkillInput;
        _lightAttackAction.started += OnLightAttackInputWrapper;
        _heavyAttackAction.started += OnHeavyAttackStart;
        _heavyAttackAction.canceled += OnHeavyAttackCancel;
        _lightAttackAction.canceled += OnLightAttackCancel;
        _healAction.started += OnHealInput;
    }

    private void OnDisable()
    {
        _playerMap.Disable();

        _leftSkillAction.started -= OnLeftSkillInput;
        _rightSkillAction.started -= OnRightSkillInput;
        _lightAttackAction.started -= OnLightAttackInputWrapper;
        _heavyAttackAction.started -= OnHeavyAttackStart;
        _heavyAttackAction.canceled -= OnHeavyAttackCancel;
        _lightAttackAction.canceled -= OnLightAttackCancel;
        _healAction.started -= OnHealInput;
    }

    // --- NEW: Input Action Wrappers ---
    private void OnLeftSkillInput(InputAction.CallbackContext ctx) => AttemptSkillCast(true);
    private void OnRightSkillInput(InputAction.CallbackContext ctx) => AttemptSkillCast(false);
    // With a bow out (PlayerBow), the attack buttons shoot instead of punching.
    private void OnLightAttackInputWrapper(InputAction.CallbackContext ctx)
    {
        if (_bow != null && _bow.IsActive) { _bow.QuickShot(); return; }
        PressHand(false);
    }
    private void OnLightAttackCancel(InputAction.CallbackContext ctx) => ReleaseHand(false);
    private void OnHeavyAttackStart(InputAction.CallbackContext ctx)
    {
        if (_bow != null && _bow.IsActive) { _bow.BeginCharge(); return; }
        PressHand(true);
    }
    private void OnHeavyAttackCancel(InputAction.CallbackContext ctx)
    {
        if (_bow != null && _bow.IsCharging) { _bow.ReleaseCharge(); return; }
        ReleaseHand(true);
    }
    private void OnHealInput(InputAction.CallbackContext ctx) => UsePotion();
    #endregion

    // Update is called once per frame
    void Update()
    {
        if (_leftSkillCooldownTimer > 0) _leftSkillCooldownTimer -= PlayerClock.deltaTime;
        if (_rightSkillCooldownTimer > 0) _rightSkillCooldownTimer -= PlayerClock.deltaTime;

        RecoverFromCutOffAttack();
        TickFireThrow();
        TickStyles();

        if(_stateManager.RequestBufferClear)
        {
            ConsumeBuffer();
            _stateManager.RequestBufferClear = false;
        }
        if(IsStaggered)
        {
            ConsumeBuffer();
            if(!_wasStaggered) CancelHeavyWindUp();
        }
        _wasStaggered = IsStaggered;
        HoldHands();
        HandleInputBuffer();
        EndTwinHint();
        _stateManager.HasBufferedAttack = (BufferTimer > 0);

        HandleHeavyChargeTimer();
        ProcessAttackRotation();
        ProcessCombatLogic();
    }

    // Failsafe for an attack whose animation was cut short (landing during a jump attack, a stagger, ...). The
    // attack state is only ever left by the EndAttack animation event, and EndAttack even refuses to run while a
    // combo is queued, so a clip that never reaches its events leaves the player stuck in "Attacking" for good.
    // If the animator is back on plain locomotion while we still think we're attacking, end the attack.
    private float _attackIdleTimer;

    private void RecoverFromCutOffAttack()
    {
        if (_stateManager.GetCurrentState() != PlayerState.Attacking || _isCharging || _animator == null)
        {
            _attackIdleTimer = 0f;
            return;
        }

        bool backToLocomotion = !_animator.IsInTransition(0) && _animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion");
        _attackIdleTimer = backToLocomotion ? _attackIdleTimer + PlayerClock.deltaTime : 0f; // animator time, so slow-mo can't trip it

        if (_attackIdleTimer < 0.5f) return;

        Debug.LogWarning("[PlayerCombat] The attack animation ended without its EndAttack event; recovering from the stuck Attacking state.");
        _attackIdleTimer = 0f;
        _comboQueued = false;
        EndAttack();
    }

    #region InputBuffer
    // Each attack button is a hand: the light attack's the left, the heavy's the right. The punch starts as the button goes
    // down; still held before it lands, it's drawn back into that hand's heavy, which charges until it's let go. A Swift
    // gauntlet's hand only jabs. Both buttons together are the Twin Strike.
    private const float HoldForHeavy = 0.16f, Together = 0.12f;
    private const float SameHandSpeed = 0.85f;  // the same hand again: its arm isn't back yet
    private const float SameHandSeconds = 1.2f; // ...within this long of its last

    private class Hand
    {
        public bool Down, CanHold; // its button; and whether holding on may still make a heavy of this press
        public float PressedAt = -10f;
    }

    private readonly Hand _left = new Hand(), _right = new Hand();
    private bool _bufferHeavy, _bufferTwin; // what's waiting is that hand's heavy; or both hands'
    private bool _heavyHand, _heavyRight;   // a heavy's been drawn back, and by which hand
    private bool _armed;                    // this attack's hitbox has been out
    private float _paid;                    // the stamina it took
    private bool _runningAttack;
    private float _attackStarted = -10f;
    private StrikeHand _lastHand = StrikeHand.Both;
    private float _lastPunch = -10f;
    private float _tookBackAt = -10f;       // a punch turned into something else: its clip's still fading, and still has its events
    private bool Fading => PlayerClock.time - _tookBackAt < 0.14f;
    private float _swingCharge;             // how far the heavy now being swung was charged, 0 to 1

    private Hand HandOf(bool right) => right ? _right : _left;
    private static CombatInput ButtonOf(bool right) => right ? CombatInput.Heavy : CombatInput.Light; // which button, not how hard

    private bool IsSwiftHand(bool right) => StyleOf(right) == GauntletStyle.Swift;

    private GauntletStyle StyleOf(bool right)
    {
        RunTimeGauntlet gauntlet = right ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;
        return gauntlet != null && gauntlet.BaseGauntlet != null ? gauntlet.BaseGauntlet.Style : GauntletStyle.Normal;
    }

    private void PressHand(bool right)
    {
        Hand hand = HandOf(right), other = HandOf(!right);
        float now = PlayerClock.time;
        hand.Down = hand.CanHold = true;
        if (StyleOf(right) == GauntletStyle.Tether) { hand.CanHold = false; BeginTether(right); return; } // no punch: it aims its chain
        hand.PressedAt = now;
        if (TwinStrike != null && other.Down && now - other.PressedAt <= Together)
        {
            hand.CanHold = other.CanHold = false;
            BufferHand(right, false);
            _bufferTwin = true;
            return;
        }
        if (StyleOf(right) == GauntletStyle.Siege) { hand.CanHold = false; BufferHand(right, true); return; } // every press charges
        BufferHand(right, false);
    }

    private void HoldHands()
    {
        Hold(false);
        Hold(true);
    }

    private void Hold(bool right)
    {
        Hand hand = HandOf(right);
        if (!hand.Down || !hand.CanHold || PlayerClock.time - hand.PressedAt < HoldForHeavy || IsSwiftHand(right)) return;
        hand.CanHold = false;
        if (Fresh && IsHand(_currentAttackNode, right)) // the punch is on its way: drawn back
        {
            TakeBack();
            bool ran = _runningAttack;
            StartHeavy(right, ran);
        }
        else if (BufferTimer > 0f && !_bufferTwin && _currentBuffer == ButtonOf(right)) BufferHand(right, true); // still waiting its turn
    }

    // A light attack that's only just started, and hasn't struck: it can still become something else.
    private bool Fresh => _stateManager.GetCurrentState() == PlayerState.Attacking && !_armed && _currentAttackNode != null
                          && _currentAttackType == CombatInput.Light && PlayerClock.time - _attackStarted < 0.25f;

    private static bool IsHand(AttackNode node, bool right) => node.StrikingHand == (right ? StrikeHand.Right : StrikeHand.Left);

    private void TakeBack()
    {
        if (_paid > 0f) _staminaScript.RestoreStamina(_paid);
        _paid = 0f;
        _lastPunch = -10f;
        _tookBackAt = PlayerClock.time;
    }

    private void StartHeavy(bool right, bool running)
    {
        if (StyleOf(right) == GauntletStyle.Tether) return; // it only throws its chain
        AttackNode node = running ? right && RunningHeavyRight != null ? RunningHeavyRight : RunningHeavyAttack : HandNode(right, true);
        _isHoldingHeavy = _heavyHand = HandOf(right).Down;
        _heavyRight = right;
        AttemptAttack(node, running, CombatInput.Heavy);
        if (_currentAttackNode != node) _isHoldingHeavy = _heavyHand = false; // no stamina for it
    }

    private void ReleaseHand(bool right)
    {
        Hand hand = HandOf(right);
        hand.Down = hand.CanHold = false;
        if (_tetherPressed && _tetherRight == right) { ThrowHook(); return; }
        if (!_heavyHand || _heavyRight != right) return;
        _heavyHand = false;
        OnHeavyAttackReleased();
    }

    private void BufferHand(bool right, bool heavy)
    {
        _currentBuffer = ButtonOf(right);
        _bufferHeavy = heavy;
        _bufferTwin = false;
        BufferTimer = BufferDuration;
    }

    // That hand's next punch: the jab of a Swift one; or the next of its own out of the usual combo, or its heavy.
    private int _handPunches;

    private AttackNode HandNode(bool right, bool heavy)
    {
        StrikeHand hand = right ? StrikeHand.Right : StrikeHand.Left;
        if (IsSwiftHand(right)) return right ? SwiftJab.NextHeavyAttack : SwiftJab;
        if (heavy)
        {
            for (AttackNode node = StartingHeavyAttack; node != null; node = node.NextHeavyAttack)
                if (node.StrikingHand == hand) return node;
            return StartingHeavyAttack;
        }
        _ownPunches.Clear();
        for (AttackNode node = StartingLightAttack; node != null && _ownPunches.Count < 8; node = node.NextLightAttack)
            if (node.StrikingHand == hand) _ownPunches.Add(node);
        if (_ownPunches.Count == 0) return StartingLightAttack;
        AttackNode next = _ownPunches[_handPunches++ % _ownPunches.Count];
        return next != _currentAttackNode ? next : _ownPunches[_handPunches++ % _ownPunches.Count];
    }

    private readonly System.Collections.Generic.List<AttackNode> _ownPunches = new System.Collections.Generic.List<AttackNode>();

    private void OnHeavyAttackReleased()
    {
        _isHoldingHeavy = false;
        if (_isCharging)
        {
            HeavyAttackSwing();
        }
    }

    private void HandleInputBuffer()
    {
        if (_bufferHeavy && HandOf(_currentBuffer == CombatInput.Heavy).Down) return; // held: it waits
        if(BufferTimer > 0)
        {
            BufferTimer -= PlayerClock.deltaTime;
            if(BufferTimer <= 0) _currentBuffer = CombatInput.None;
        }
    }

    private void ConsumeBuffer()
    {
        _currentBuffer = CombatInput.None;
        _bufferHeavy = _bufferTwin = false;
        BufferTimer = 0;
    }
    #endregion

    #region skill Handling
    private void AttemptSkillCast(bool isLeftGauntlet)
    {
        RunTimeGauntlet targetGauntlet = isLeftGauntlet ? _statsManager.SecondaryGauntlet : _statsManager.PrimaryGauntlet;
        if (IsFireball(targetGauntlet)) { TryFireCast(isLeftGauntlet, targetGauntlet); return; }

        PlayerState currentState = _stateManager.GetCurrentState();
        if (currentState != PlayerState.Idle && currentState != PlayerState.Walking) return;
        if (_fireReleaseAt > 0f) return; // a fireball's still in the hand

        if (targetGauntlet == null || targetGauntlet.ActiveSkillGem == null) return;
        if (targetGauntlet.ActiveSkillGem.IsPassive) return; // nothing to cast, and it must not cost mana
        // A bow gem is a toggle: this gauntlet's bow comes out, or goes away. It costs mana while out, not to cast.
        if (targetGauntlet.ActiveSkillGem.Category == SkillCategory.Bow) { _bow.Toggle(isLeftGauntlet); return; }

        SkillGemData slottedSkill = targetGauntlet.ActiveSkillGem;

        if (!_manaScript.HasEnoughMana(_manaScript.SkillCost)) return;
        _manaScript.ConsumeMana(_manaScript.SkillCost);

        ForceSnapToLockOn();
        _currentlyCastingGauntlet = targetGauntlet;
        _castingRight = !isLeftGauntlet;
        _currentSpawnPoint = isLeftGauntlet ? _leftSkillSpawnPoint : _rightSkillSpawnPoint;

        ConsumeBuffer();

        _stateManager.CarryMomentum = false;
        _stateManager.CurrentLungeSpeed = 0f;
        _stateManager.SetPlayerState(PlayerState.Attacking);

        SkillVariation? variant = slottedSkill.GetVariationForElement(targetGauntlet.Element);

        if (variant.HasValue)
        {
            if (isLeftGauntlet && variant.Value.LeftGauntletAnim != null)
            {
                // Swap the empty dummy state with the actual left-handed animation
                _overrideController["CastLeft_Dummy"] = variant.Value.LeftGauntletAnim;
                _animator.SetTrigger("CastLeftSkill");
            }
            else if (!isLeftGauntlet && variant.Value.RightGauntletAnim != null)
            {
                // Swap the empty dummy state with the actual right-handed animation
                _overrideController["CastRight_Dummy"] = variant.Value.RightGauntletAnim;
                _animator.SetTrigger("CastRightSkill");
            }
            else
            {
                Debug.LogWarning($"Missing animation clip on {slottedSkill.Name} for the active gauntlet!");
            }
        }
    }

    public void ExecuteSkillWindUpVFX()
    {
        if (_currentlyCastingGauntlet == null || _currentlyCastingGauntlet.ActiveSkillGem == null) return;

        SkillVariation? variant = _currentlyCastingGauntlet.ActiveSkillGem.GetVariationForElement(_currentlyCastingGauntlet.Element);

        if (variant.HasValue && variant.Value.WindUpVFXPrefab != null && _currentSpawnPoint != null)
        {
            // Instantiate the VFX and set the hand (_currentSpawnPoint) as its parent
            GameObject vfx = Instantiate(variant.Value.WindUpVFXPrefab, _currentSpawnPoint.position, _currentSpawnPoint.rotation, _currentSpawnPoint);
            //Destroy if Particle System doesnt stop on its own
            Destroy(vfx, 2f);
        }
    }

    public void ExecuteSkillSpawn()
    {
        if (_currentlyCastingGauntlet == null || _currentlyCastingGauntlet.ActiveSkillGem == null)
        {
            Debug.LogWarning("ExecuteSkillSpawn fired, but no gauntlet was cached!");
            return;
        }

        SkillGemData slottedSkill = _currentlyCastingGauntlet.ActiveSkillGem;
        ElementType currentElement = _currentlyCastingGauntlet.Element; // an infusion gem's, or its own

        GameObject prefabToSpawn = slottedSkill.GetPrefabForElement(currentElement);

        if (prefabToSpawn != null && _currentSpawnPoint != null)
        {
            GameObject activeSkill = Instantiate(prefabToSpawn, _currentSpawnPoint.position, transform.rotation);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Skills/Skill_" + currentElement, _currentSpawnPoint.position);

            BaseSkillProjectile projectileScript = activeSkill.GetComponent<BaseSkillProjectile>();
            if (projectileScript != null)
            {
                Transform currentTarget = null;
                //handle the chance the player is locked on to an enemy
                if (_stateManager.IsLockedOn && PlayerCamera.Instance != null)
                {
                    currentTarget = PlayerCamera.Instance.currentLockOnTarget;
                }

                // Nothing locked on: a throw flies where the camera looks (level, at hand height), whichever way he
                // faces, converging on the line through him so either palm lands on the same spot.
                if (currentTarget == null)
                {
                    Vector3 ahead = transform.position + FireAim() * 20f;
                    ahead.y = _currentSpawnPoint.position.y;
                    activeSkill.transform.rotation = Quaternion.LookRotation(ahead - _currentSpawnPoint.position);
                }
                projectileScript.CastFrom(_castingRight ? _rightHitbox : _leftHitbox, currentElement, PassiveFor(_castingRight), _currentlyCastingGauntlet.ActiveSkillTier);
                projectileScript.Initialize(_statsManager.DamageOf(_castingRight) * GemTierInfo.SkillDamageMultiplier(_currentlyCastingGauntlet.ActiveSkillTier), _statsManager.CurrentMaxPoise, currentTarget);
            }
        }

        QueueConduitEcho(); // a Conduit hand's skill goes off a second time
        _currentlyCastingGauntlet = null;
        _currentSpawnPoint = null;
    }

    // ---- The palm throw (every element's projectile, its own ball and twist): small and quick, thrown from the palm standing, on the move, out of a roll, or cutting a swing
    // short. Its own path, not the other skills' cast states: it's released and ended by these timers, not by events.
    private const float FireCooldown = 0.5f; // per hand
    private const float FireRelease = 0.13f; // into the throw, as it leaves the palm
    private const float FireRecover = 0.4f;  // a standing throw hands back by then
    private float _leftFireReady, _rightFireReady;
    private float _fireReleaseAt = -1f, _fireEndAt = -1f, _castLayerUntil = -1f;
    private const float SpinMin = 0.3f;      // a spin out of a roll lasts what's left of the roll, at least this
    private const float SpinClip = 0.5f;     // Fire_RollThrow's length, played faster or slower to fit
    private const float SpinRelease = 0.65f; // through the spin, as he comes back round to the front
    private static readonly int FireSpinSpeed = Animator.StringToHash("FireSpinSpeed");
    private bool _fireLeft, _fireStanding;
    private int _castLayer = -1;

    private Transform LockTarget => _stateManager.IsLockedOn && PlayerCamera.Instance != null ? PlayerCamera.Instance.currentLockOnTarget : null;

    // Where a throw goes with nothing locked on: the way the camera looks, level.
    private Vector3 FireAim()
    {
        Vector3 look = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up) : Vector3.zero;
        return look.sqrMagnitude < 0.01f ? transform.forward : look.normalized;
    }

    private static bool IsFireball(RunTimeGauntlet g) => g != null && g.ActiveSkillGem != null && !g.ActiveSkillGem.IsPassive
        && g.ActiveSkillGem.Category == SkillCategory.Projectile; // every element throws the same way

    private void TryFireCast(bool left, RunTimeGauntlet gauntlet)
    {
        PlayerState state = _stateManager.GetCurrentState();
        bool moving = state == PlayerState.Walking || state == PlayerState.Running;
        bool rolling = state == PlayerState.Dodging && _movement.IsRolling;
        // A swing once it's landed, or a throw's follow-through (the other hand's, or this one's once it's cooled down).
        bool swinging = state == PlayerState.Attacking && _stateManager.CanCancelAttack && (_currentAttackNode != null || _fireEndAt > 0f);
        if (state != PlayerState.Idle && !moving && !rolling && !swinging) return;
        if (_fireReleaseAt > 0f) return; // one throw at a time
        if (PlayerClock.time < (left ? _leftFireReady : _rightFireReady)) return;
        if (!_manaScript.HasEnoughMana(_manaScript.SkillCost)) return;
        _manaScript.ConsumeMana(_manaScript.SkillCost);
        if (left) _leftFireReady = PlayerClock.time + FireCooldown; else _rightFireReady = PlayerClock.time + FireCooldown;

        _currentlyCastingGauntlet = gauntlet;
        _castingRight = !left;
        _currentSpawnPoint = left ? _leftSkillSpawnPoint : _rightSkillSpawnPoint;
        _fireLeft = left;
        ConsumeBuffer();

        if (rolling)
        {
            // The roll keeps its way and its i-frames; only the somersault becomes a turn about the vertical, the palm
            // coming round to the front to throw. It fills what's left of the roll (held a little longer if that's short).
            float spin = Mathf.Max(_movement.RollTimeLeft, SpinMin);
            _movement.HoldRollFor(spin);
            _stateManager.ThrowQueued = true;
            _animator.SetFloat(FireSpinSpeed, SpinClip / spin);
            _animator.CrossFadeInFixedTime("Fire_RollThrow_" + (left ? "L" : "R"), 0.08f, 0, 0f);
            _fireStanding = false;
            _fireReleaseAt = PlayerClock.time + spin * SpinRelease;
            _fireEndAt = PlayerClock.time + spin;
            return;
        }

        if (moving)
        {
            // The arms throw; the legs keep going.
            if (_castLayer < 0) _castLayer = _animator.GetLayerIndex("Cast");
            _animator.Play("Fire_PalmThrow_" + (left ? "L" : "R"), _castLayer, 0f);
            _castLayerUntil = PlayerClock.time + FireRecover + 0.05f;
            _fireStanding = false;
            _fireReleaseAt = PlayerClock.time + FireRelease;
            return;
        }

        if (swinging)
        {
            DisarmTargetHitbox();
            CancelHeavyWindUp();
            _currentAttackNode = null;
            _canCombo = false;
        }
        StartFireThrow("Fire_PalmThrow_", swinging ? 0.06f : 0.08f);
    }

    private void StartFireThrow(string state, float fade)
    {
        ForceSnapToLockOn();
        if (LockTarget == null) transform.rotation = Quaternion.LookRotation(FireAim()); // standing: he turns to throw where the camera looks
        _stateManager.CarryMomentum = false;
        _stateManager.CanCancelAttack = false;
        _stateManager.SetPlayerState(PlayerState.Attacking);
        _comboQueued = true; // a cut swing's EndAttack, still fading out, mustn't end the throw
        _animator.CrossFadeInFixedTime(state + (_fireLeft ? "L" : "R"), fade, 0, 0f);
        _fireStanding = true;
        _fireReleaseAt = PlayerClock.time + FireRelease;
        _fireEndAt = PlayerClock.time + FireRecover;
    }

    private void TickFireThrow()
    {
        PlayerState state = _stateManager.GetCurrentState();

        if (_fireReleaseAt > 0f && PlayerClock.time >= _fireReleaseAt)
        {
            _fireReleaseAt = -1f;
            bool spinning = _stateManager.ThrowQueued;
            bool cut = _healthScript.IsDead || state == PlayerState.Staggered || state == PlayerState.Trapped
                       || (_fireStanding ? state != PlayerState.Attacking : !spinning && state == PlayerState.Dodging);
            if (cut) _currentlyCastingGauntlet = null;
            else
            {
                ExecuteSkillSpawn();
                if (_fireStanding) _stateManager.CanCancelAttack = _canCombo = true; // the follow-through: free to roll, swing or throw
            }
        }

        if (_fireEndAt > 0f && PlayerClock.time >= _fireEndAt)
        {
            _fireEndAt = -1f;
            _stateManager.ThrowQueued = false; // a spin's done
            if (_currentAttackNode == null) // not taken over by a swing, which owns these now
            {
                _comboQueued = _canCombo = false;
                _stateManager.CanCancelAttack = false;
                if (state == PlayerState.Attacking) _stateManager.SetPlayerState(PlayerState.Idle);
            }
        }

        _movement.Casting = PlayerClock.time < _castLayerUntil; // on the move: he turns to the camera's way and strafes

        if (_castLayer >= 0)
        {
            bool on = PlayerClock.time < _castLayerUntil
                      && (state == PlayerState.Walking || state == PlayerState.Running || state == PlayerState.Idle);
            float w = Mathf.MoveTowards(_animator.GetLayerWeight(_castLayer), on ? 1f : 0f, PlayerClock.deltaTime / (on ? 0.05f : 0.12f));
            _animator.SetLayerWeight(_castLayer, w);
        }
    }

    #endregion

    /// <summary>Drinks a potion if he can (standing or walking, hurt, with one left). Also what the Heal key does.</summary>
    public void UsePotion()
    {
        PlayerState currentState = _stateManager.GetCurrentState();
        if(currentState != PlayerState.Idle && currentState != PlayerState.Walking) return;

        if(_healthScript != null && _healthScript.TryConsumePotion())
        {
            ConsumeBuffer();
            _stateManager.SetPlayerState(PlayerState.Healing);
            _animator.SetTrigger("DrinkPotion");
            if (MetricsTracker.Instance != null)
            {
                MetricsTracker.Instance.RecordPotionUsed();
            }
        }
    }

    private void ProcessCombatLogic()
    {
        if(_currentBuffer == CombatInput.None) return;
        PlayerState currentState = _stateManager.GetCurrentState();

        if(currentState == PlayerState.Dodging || currentState == PlayerState.Staggered || currentState == PlayerState.Trapped) return;

        bool right = _currentBuffer == CombatInput.Heavy;
        if (currentState == PlayerState.Airborne)
        {
            AttemptAttack(right || JumpAttackLeft == null ? JumpAttack : JumpAttackLeft, true, CombatInput.Heavy);
            return;
        }

        bool running = currentState == PlayerState.Running;
        bool free = running || currentState == PlayerState.Idle || currentState == PlayerState.Walking
                    || (currentState == PlayerState.Attacking && _canCombo);
        if (_bufferTwin)
        {
            if (!free && !Fresh) return;
            if (!free) TakeBack(); // the first hand's punch, a moment ago
            AttemptAttack(TwinStrike, running, CombatInput.Heavy);
            if (_currentAttackNode == TwinStrike) TwinDone();
            return;
        }
        if (!free) return;
        if (running && TryCometDash(right)) return;
        if (_bufferHeavy) StartHeavy(right, running);
        else if (running) AttemptAttack(right && RunningLightRight != null ? RunningLightRight : RunningLightAttack, true, CombatInput.Light);
        else AttemptAttack(HandNode(right, false), false, CombatInput.Light);
    }

    // ---- The Twin Strike's buttons, shown the first time something's waiting for one.
    private static bool _twinTaught;
    private float _twinHint = -1f; // up until then, in real time

    /// <summary>An enemy's elements are both there, and it won't go off by itself.</summary>
    public void TeachTwin()
    {
        if (_twinTaught || TwinStrike == null || KeyHints.Showing || !KeyHints.Enabled) return;
        _twinTaught = true;
        _twinHint = Time.unscaledTime + 9f;
        KeyHints.Show(new KeyHints.Row { Action = "LightAttack+HeavyAttack", Label = MetaUi.L("Meta_Twin_Hint") });
    }

    private void TwinDone()
    {
        if (_twinHint < 0f) return;
        KeyHints.Tick(0);
        _twinHint = Mathf.Min(_twinHint, Time.unscaledTime + 1.5f);
    }

    private void EndTwinHint()
    {
        if (_twinHint < 0f || Time.unscaledTime < _twinHint) return;
        _twinHint = -1f;
        KeyHints.Hide();
    }

    private void AttemptAttack(AttackNode node, bool keepMomentum, CombatInput attackType)
    {
        {
            if(node == null) return;

            _paid = 0f;
            if (PaysInBlood(node)) { } // a Bloodbound hand: health, not stamina
            else if (_stateManager.IsInCombat)
            {
                // We ARE in combat: enforce stamina rules strictly
                if(!_staminaScript.HasEnoughStamina(node.StaminaCost))
                {
                    ConsumeBuffer();
                    return;
                }
                _paid = _staminaScript.CurrentStamina;
                _staminaScript.ConsumeStamina(node.StaminaCost);
                _paid -= _staminaScript.CurrentStamina;
            }

            _stateManager.CarryMomentum = keepMomentum;
            _isRotationLocked = true;

            // The same hand again, at once: slower, as an arm that isn't back yet. Never a Swift one's.
            bool light = attackType == CombatInput.Light;
            bool again = light && !keepMomentum && node.StrikingHand == _lastHand && PlayerClock.time - _lastPunch < SameHandSeconds
                         && !IsSwiftHand(node.StrikingHand == StrikeHand.Right);
            _lastHand = node.StrikingHand;
            _lastPunch = _attackStarted = PlayerClock.time;
            DisarmTargetHitbox(); // the last punch's, if this one's come before its own clip put it away
            _armed = false;
            _swingCharge = 0f;
            _runningAttack = keepMomentum && _stateManager.GetCurrentState() != PlayerState.Airborne;

            _currentAttackNode = node;
            _currentAttackType = attackType;
            _canCombo = false;
            _comboQueued = true;

            _hasPlayedHeavyAudio = false;

            //_stateManager.CurrentLungeSpeed = node.LungeForce; Removed for Testing a better way
            _stateManager.CanCancelAttack = false;
            _stateManager.SetPlayerState(PlayerState.Attacking);
            // The light attacks' states play at this parameter's speed. (Wind on both hands: quicker light punches.)
            _animator.SetFloat(AttackSpeed, (light && _statsManager.Resonance == ElementType.Wind ? ResonantWindSpeed : 1f) * (again ? SameHandSpeed : 1f)
                                            * (light ? WindJabSpeed(node) * BloodWindSpeed(node) : 1f));
            StartClip(node, keepMomentum);
            ConsumeBuffer();
        }
    }

    // Faded straight to: a trigger waits for whatever transition's already going on, a punch's return to standing included.
    private void StartClip(AttackNode node, bool keepMomentum)
    {
        int state = Animator.StringToHash(node.AnimationTrigger);
        if ((keepMomentum && !_runningAttack) || !_animator.HasState(0, state)) { _animator.SetTrigger(state); return; } // a jump's has its own way in
        bool swift = node.StrikingHand != StrikeHand.Both && IsSwiftHand(node.StrikingHand == StrikeHand.Right);
        _animator.CrossFadeInFixedTime(state, _runningAttack ? 0.18f : _currentAttackType == CombatInput.Heavy ? 0.07f : swift ? 0.06f : 0.1f, 0, 0f);
    }

    //instant snap for spells
    private void ForceSnapToLockOn()
    {
        // Only snap if we are actively locked on to a valid target
        if (_stateManager.IsLockedOn && PlayerCamera.Instance != null && PlayerCamera.Instance.currentLockOnTarget != null)
        {
            Vector3 directionToTarget = PlayerCamera.Instance.currentLockOnTarget.position - transform.position;
            directionToTarget.y = 0; // Keep the rotation strictly horizontal so we don't tilt into the floor

            if (directionToTarget != Vector3.zero)
            {
                // Bypass Slerp and instantly snap the rotation
                transform.rotation = Quaternion.LookRotation(directionToTarget.normalized);
            }
        }
    }

    private void ProcessAttackRotation()
    {
        if (_stateManager.GetCurrentState() != PlayerState.Attacking) return;

        // LOCK-ON
        if (_stateManager.IsLockedOn && PlayerCamera.Instance != null && PlayerCamera.Instance.currentLockOnTarget != null)
        {
            // Track the enemy during the wind-up phase (while _isRotationLocked is true).
            // Once the hitbox is armed (_isRotationLocked = false), we stop tracking so the swing follows through naturally.
            if (_isRotationLocked)
            {
                Vector3 directionToTarget = PlayerCamera.Instance.currentLockOnTarget.position - transform.position;
                directionToTarget.y = 0; // Keep the rotation strictly horizontal

                if (directionToTarget != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(directionToTarget.normalized);

                    // Check if we are performing a running attack
                    bool isRunningAttack = _runningAttack;

                    // Use a slower turn speed (e.g., 5f) for running attacks to create U-turn arc,
                    // and a fast snap (30f) for standing/walking attacks
                    float currentTurnSpeed = isRunningAttack ? 5f : 30f;

                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, currentTurnSpeed * PlayerClock.deltaTime);
                }
            }
        }
        // FREE-AIM BEHAVIOR
        else
        {
            // He turns to the way the stick's held while the punch winds up (or charges), easing round so he's there by
            // the time it lands, and holds that through the hit and after: no snapping round as the fist goes out.
            if (!_isRotationLocked || _currentAttackNode == null) return;

            Vector3 way = _stateManager.MoveDirectionIntent;
            if (way != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(way);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, (_runningAttack ? RunningTurn : WindUpTurn) * PlayerClock.deltaTime);
            }
        }
    }

    private const float WindUpTurn = 14f, RunningTurn = 5f; // how quickly he comes round as a punch winds up; a running one arcs

    // Heavy charge VFX: one per fist, built the first time that hand charges.
    private ChargePulseVFX _leftChargeVfx, _rightChargeVfx, _activeChargeVfx;

    private void BeginChargeVfx()
    {
        bool right = _currentAttackNode != null && _currentAttackNode.StrikingHand != StrikeHand.Left;
        HitboxController fist = right ? _rightHitbox : _leftHitbox;
        if (fist == null) return;

        ref ChargePulseVFX slot = ref (right ? ref _rightChargeVfx : ref _leftChargeVfx);
        if (slot == null) slot = ChargePulseVFX.Create(fist.transform);

        RunTimeGauntlet gauntlet = right ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;

        _activeChargeVfx = slot;
        _activeChargeVfx.Begin(ChargePulseVFX.ElementColor(gauntlet != null ? gauntlet.Element : ElementType.Physical));
    }

    private void HandleHeavyChargeTimer()
    {
        if(!_isCharging)
        {
            // Charge ended some other way (interrupted); let the effect fade without a burst.
            if (_activeChargeVfx != null && _activeChargeVfx.IsActive) _activeChargeVfx.Cancel();
            return;
        }

        float maxCharge = EffectiveMaxCharge();
        _activeChargeVfx?.SetCharge(_chargeTimer / maxCharge);
        _chargeTimer += PlayerClock.deltaTime;
        // Drawn slowly back, then held there: left to itself the clip would run on into the swing.
        _animator.speed = _chargeTimer < ChargeDrawSeconds ? _pullBackSpeed : 0f;
        if(_chargeTimer >= maxCharge)
        {
            HeavyAttackSwing();
        }
    }

    private const float ChargeDrawSeconds = 0.18f;

    /// <summary>True while the player is winding up a heavy attack (enemies read this as an opening).</summary>
    public bool IsChargingHeavy => _isCharging;

    #region Empowered Attacks (passive skill gem)
    // The passive skill gem only changes punches thrown by the gauntlet it is socketed in:
    // right fist = Primary gauntlet, left fist = Secondary. Fire / Ice / Lightning add on-hit effects in
    // HitboxController (AttackPassiveEffects); Earth and Wind change the swing itself, here.
    private const float EarthChargeScale = 1.5f;     // heavy takes longer to charge...
    private const float EarthLightPoiseTaken = 0.4f; // ...basic attacks shrug off hits...
    private const float EarthHeavyPoiseTaken = 1.6f; // ...but a heavy is easy to break
    private const float WindChargeScale = 0.5f;      // heavy charges twice as fast
    private const float WindChargeBonus = 1.0f;      // and gains up to +100% (instead of +50%) for a full charge
    private const float WindWindUpScale = 1.25f;     // and winds up faster
    // With no Attunement, a little of the same
    private const float ResonantWindSpeed = 1.1f;
    private static readonly int AttackSpeed = Animator.StringToHash("AttackSpeed");
    private const float FaintEarthPoiseTaken = 0.8f;
    private const float FaintWindChargeScale = 1f / 1.2f;
    // A Swift gauntlet has no heavy to charge: Wind quickens its jabs instead.
    private const float SwiftWindSpeed = 1.25f, FaintSwiftWindSpeed = 1.1f;

    private float WindJabSpeed(AttackNode node)
    {
        if (node.StrikingHand == StrikeHand.Both) return 1f;
        AttackPassive passive = PassiveFor(node.StrikingHand == StrikeHand.Right);
        if (!passive.Jab || passive.Element != ElementType.Wind) return 1f;
        return passive.Active ? SwiftWindSpeed : FaintSwiftWindSpeed;
    }

    private AttackPassive PassiveFor(bool rightFist)
    {
        RunTimeGauntlet gauntlet = rightFist ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;
        if (gauntlet == null || gauntlet.BaseGauntlet == null) return default;

        SkillGemData gem = gauntlet.ActiveSkillGem;
        return new AttackPassive
        {
            Active = gem != null && gem.IsPassive,
            Infusion = gauntlet.InfusionTier,
            Jab = gauntlet.BaseGauntlet.Style == GauntletStyle.Swift,
            Style = gauntlet.BaseGauntlet.Style,
            Element = gauntlet.Element,
            Resonant = gauntlet.Element != ElementType.Physical && _statsManager.Resonance == gauntlet.Element,
            Tier = gauntlet.ActiveSkillTier,
        };
    }

    // The passive of whichever fist the current attack uses (same hand rule as ArmTargetHitbox).
    private AttackPassive CurrentPassive =>
        _currentAttackNode == null ? default : PassiveFor(_currentAttackNode.StrikingHand == StrikeHand.Right);

    private float EffectiveMaxCharge()
    {
        float max = MaxChargeDuration;
        AttackPassive passive = CurrentPassive;

        if (passive.Active)
        {
            if (passive.Element == ElementType.Earth) max *= EarthChargeScale;
            else if (passive.Element == ElementType.Wind) max *= WindChargeScale;
        }
        else if (passive.Element == ElementType.Wind) max *= FaintWindChargeScale;
        if (passive.Style == GauntletStyle.Siege) max *= SiegeChargeScale;
        return Mathf.Max(0.01f, max);
    }

    /// <summary>How much of an incoming hit's poise damage lands right now (PlayerHealth multiplies by it).</summary>
    public float IncomingPoiseMultiplier()
    {
        if (_currentAttackNode == null || _stateManager.GetCurrentState() != PlayerState.Attacking) return 1f;

        AttackPassive passive = CurrentPassive;
        if (passive.Style == GauntletStyle.Siege && _isCharging) return 0f; // nothing breaks a Siege charge
        if (passive.Element != ElementType.Earth) return 1f;
        if (passive.Resonant && _isCharging) return 0f; // Earth on both hands: nothing breaks a charge
        bool heavy = _currentAttackType == CombatInput.Heavy || _isCharging;
        if (!passive.Active) return heavy ? 1f : FaintEarthPoiseTaken;

        return (_currentAttackType == CombatInput.Heavy || _isCharging) ? EarthHeavyPoiseTaken : EarthLightPoiseTaken;
    }
    #endregion

#region AnimationEvents
    public void ArmTargetHitbox()
    {
        if (_currentAttackNode == null || Fading) return;
        _isRotationLocked = false;
        _armed = true;
        bool both = _currentAttackNode.StrikingHand == StrikeHand.Both;
        _activeHitbox = _secondHitbox = null;
        if (both)
        {
            _activeHitbox = ArmFist(false, true);
            _secondHitbox = ArmFist(true, true);
            TwinFx();
        }
        else _activeHitbox = ArmFist(_currentAttackNode.StrikingHand == StrikeHand.Right, false);
    }

    private HitboxController _secondHitbox; // the Twin Strike's other fist

    private HitboxController ArmFist(bool right, bool twin)
    {
        HitboxController fist = right ? _rightHitbox : _leftHitbox;
        RunTimeGauntlet gauntlet = right ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;
        int currentPoise = Mathf.RoundToInt(_statsManager.CurrentPoiseDamage); // need to add poiseDamage to _statsManager
        AttackPassive passive = PassiveFor(right);
        passive.Twin = twin;

        float maxBonus = passive.Active && passive.Element == ElementType.Wind ? WindChargeBonus : passive.Style == GauntletStyle.Siege ? SiegeChargeBonus : 0.5f;
        float chargeBonus = 1f + _swingCharge * maxBonus;
        int finalDamage = Mathf.RoundToInt(Mathf.RoundToInt(_statsManager.DamageOf(right)) * _currentAttackNode.DamageMult * chargeBonus
                                           * StyleDamage(passive.Style));
        if (passive.Style == GauntletStyle.Siege) SiegeShockwave(gauntlet, finalDamage);
        int finalPoise = Mathf.RoundToInt(currentPoise * _currentAttackNode.DamageMult * chargeBonus);

        // Attunement in a Swift gauntlet: its first jab out of a quick step lands twice as hard, with the other hand's
        // element bursting round it.
        if (passive.Jab && passive.Active && _currentAttackType == CombatInput.Light && PlayerClock.time - _movement.LastStep < AttunedStepSeconds)
        {
            _movement.LastStep = -10f;
            finalDamage *= 2;
            SteamAchievements.Unlock(SteamAchievements.StepAndJab);
            StyleAttunement.Burst(_healthScript, transform.position + transform.forward * 1.6f, 2.2f, _statsManager.OtherElement(gauntlet),
                gauntlet.ActiveSkillTier, finalDamage * 0.5f, this);
        }

        if (fist != null) fist.EnableCollider(finalDamage, finalPoise, _currentAttackType, gauntlet != null ? gauntlet.Element : ElementType.Physical, passive);
        return fist;
    }

    // Both fists meeting: each hand's colour, and a ring over the floor.
    private void TwinFx()
    {
        Vector3 at = transform.position + transform.forward * 1.1f + Vector3.up * 0.35f;
        for (int side = 0; side < 2; side++)
        {
            RunTimeGauntlet gauntlet = side == 1 ? _statsManager.PrimaryGauntlet : _statsManager.SecondaryGauntlet;
            Hue hue = Hue.From(PlayerBow.Colour(gauntlet != null ? gauntlet.Element : ElementType.Physical));
            HellFx.Splinters(at + transform.right * (side == 1 ? 0.15f : -0.15f), 1.7f, hue, 0.22f);
            HellFx.GroundRing(EnemyFx.FloorUnder(at), 0.4f, 2.6f - side * 0.7f, hue, 0.35f, 0.82f);
        }
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.forward, 0.12f);
        HitFeel.Rumble(0.4f, 0.6f, 0.12f);
    }

    public void DisarmTargetHitbox()
    {
        if (_activeHitbox != null) _activeHitbox.DisableCollider();
        if (_secondHitbox != null) _secondHitbox.DisableCollider();
        _activeHitbox = _secondHitbox = null;
    }

    public void OpenComboWindow()
    {
        _canCombo = true;
        _comboQueued = false;

        _stateManager.CanCancelAttack = true;
    }

    public void EndAttack()
    {
        Debug.Log(_comboQueued);
        if(_comboQueued) return;
        Debug.Log("Test 2");
        _currentAttackNode = null;
        _canCombo = false;
        _comboQueued = false;
        _stateManager.CanCancelAttack = false;

        if (_stateManager.GetCurrentState() == PlayerState.Attacking)
        {
            _stateManager.SetPlayerState(PlayerState.Idle);
        }
    }

    // A hit cuts the swing off, but its clip keeps playing and firing events while the animator blends into
    // the stagger, so those events must not restart the charge or lunge the player back through the knockback.
    private bool IsStaggered => _stateManager.GetCurrentState() == PlayerState.Staggered;
    private bool _wasStaggered;

    private void CancelHeavyWindUp()
    {
        _isCharging = false;
        _chargeTimer = 0f;
        _animator.speed = 1f;
    }

    public void AttemptHeavyChargePause()
    {
        if (IsStaggered) return;

        if (_isHoldingHeavy && !_isCharging && !_armed)
        {
            _isCharging = true;
            _chargeTimer = 0f;
            _animator.speed = _pullBackSpeed;
            BeginChargeVfx();
        }
    }

    public void HeavyAttackWindUp()
    {
        if (IsStaggered) return;

        if (!_isCharging)
        {
            AttackPassive passive = CurrentPassive;
            bool wind = passive.Active && passive.Element == ElementType.Wind;
            // Drawn back out of a punch, it's been winding up as long as the button's been held already.
            _animator.speed = _normHeavyWindUp * (wind ? WindWindUpScale : 1f) * (Fading ? 1.6f : 1f);
        }
    }

    public void HeavyAttackSwing()
    {
        if (IsStaggered) return;

        _animator.speed = 1f;

        // Only a swing that was really charging goes off; the animation event also calls this on uncharged swings.
        if (_isCharging)
        {
            _activeChargeVfx?.Release();
            _swingCharge = Mathf.Clamp01(_chargeTimer / EffectiveMaxCharge()); // for the hit, when it comes
        }
        _isCharging = false;
        _chargeTimer = 0f;

        if (!_hasPlayedHeavyAudio)
        {
            PlayerAudio audioScript = GetComponentInChildren<PlayerAudio>();
            if (audioScript != null)
            {
                audioScript.PlayHeavyAttack();
            }

            // Close the latch so the timeline bookmark can't trigger it again
            _hasPlayedHeavyAudio = true;
        }
    }

    public void ApplyLungeForce()
    {
        if (IsStaggered || Fading || _currentAttackNode == null) return;

        _stateManager.CurrentLungeSpeed = _currentAttackNode.LungeForce;
    }
#endregion
}