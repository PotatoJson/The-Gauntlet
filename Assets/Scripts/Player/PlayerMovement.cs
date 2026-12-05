using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    #region Variables
    [Header("Movement Settings")]
    public float walkSpeed = 5f;
    public float sprintSpeed = 9f;
    
    [Header("Sprint / Roll Input)")]
    [Tooltip("How long to hold the button before it counts as a Sprint instead of a Roll")]
    public float holdToSprintTime = 0.2f; 
    private bool _isRollButtonHeld;
    private float _rollButtonHoldTimer;
    private bool _isSprinting;

    [Header("Stamina Costs")]
    public float rollStaminaCost = 15f;
    public float jumpStaminaCost = 10f;
    public float sprintStaminaDrainRate = 15f; // Drain per second
    
    [Header("Combat Settings")]
    public bool isTargetLocked = false;
    /// <summary>Bow out (PlayerBow): strafe facing where the camera looks, slower, no sprint.</summary>
    [System.NonSerialized] public bool Aiming;
    /// <summary>A fireball thrown on the move (PlayerCombat): he strafes facing where the camera looks while it leaves.</summary>
    [System.NonSerialized] public bool Casting;
    private const float AimSpeedScale = 0.7f;
    private const float GuardSpeedScale = 0.5f;
    private const float AttackBrake = 12f; // how quickly a walk runs down into a punch
    
    [Header("Roll Settings")]
    public AnimationCurve rollSpeedCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
    public float rollDistanceMultiplier = 15f; 
    public float rollDuration = 0.75f;         
    public float rollCooldown = 0.2f;          
    
    [Header("Roll I-Frames")]
    public float iFrameStartTime = 0f; 
    public float iFrameDuration = 0.35f; 
    
    [Header("Rotation Settings")]
    public float rotationSpeed = 15f; 
    public float strafeTurnSpeed = 20f; 

    [Header("Buffering")]
    public float bufferWindow = 0.2f; 
    private float _rollBufferTimer;
    private bool _hasBufferedRoll;

    [Header("Physics")]
    public float gravity = -9.81f;
    public float gravityMultiplier = 2.0f;
    public float jumpHeight = 2.0f;

    [Header("Jump Settings")]
    [Tooltip("How long the player can still jump after falling off a ledge.")]
    public float coyoteTime = 0.15f; 
    private float _coyoteTimeCounter;

    [Header("Trap Mechanic")]
    [Tooltip("How many seconds get shaved off the trap timer every time they mash/wiggle WASD")]
    public float mashReductionAmount = 0.4f; 
    private float _currentTrapTimer;
    private Vector2 _lastMashInput;

    // Internal Variables
    private CharacterController _controller;
    private bool _isMouseInput;
    private PlayerControls _input; 
    private Vector2 _cameraInput;
    private Transform _cameraTransform;
    
    private Vector3 _velocity;
    private Vector2 _moveInput;
    private float _smoothSpeed;
    private float _targetSpeed;
    private Vector3 _horizontalVelocity;
    private PlayerStamina _playerStamina;
    private PlayerMotionFx _motionFx;
    private PlayerGuard _guard; // a Guard gauntlet's block and parry, in place of the roll

    /// <summary>Arms up, blocking (PlayerGuard): strafes facing where the camera looks, slowly.</summary>
    public bool Guarding => _guard != null && _guard.IsUp;

    // Roll Logic
    private bool _isRolling;
    public bool IsRolling => _isRolling;
    private float _rollTimer;
    private float _rollCooldownTimer;
    private Vector3 _rollDirection;
    [SerializeField] private float _moveRollCancel;
    [SerializeField] private float _combatRollCancel;
 
    // The Swift gauntlet's quick step: this in place of the roll
    private const float StepSeconds = 0.28f;
    private const float StepSpeed = 23f;
    private const float StepIFrames = 0.22f;
    private const float StepCooldown = 0.3f;
    private const float StepStaminaCost = 9f;
    private bool _stepping;   // the roll under way is a quick step
    private PlayerStatsManager _stats;

    /// <summary>When the last quick step began (PlayerClock); Attunement in a Swift gauntlet empowers the jab after one.</summary>
    [System.NonSerialized] public float LastStep = -10f;

    private float RollSeconds => _stepping ? StepSeconds : rollDuration;

    // A fireball thrown mid-roll (PlayerCombat): the roll keeps its way and turns into a spin, held at least this long.
    private float _rollHold;
    public float RollTimeLeft => _isRolling ? Mathf.Max(0f, RollSeconds - _rollTimer) : 0f;
    public void HoldRollFor(float seconds) => _rollHold = _rollTimer + seconds;

    /// <summary>Where he last stood a moment ago, for a fall out of the map. Null until he's stood somewhere.</summary>
    public Vector3? SafeGround { get; private set; }
    private Vector3? _safeNext;
    private float _safeTimer;

    private void NoteSafeGround()
    {
        _safeTimer += Time.deltaTime;
        if (_safeTimer < 0.5f) return;
        _safeTimer = 0f;
        PlayerState state = _stateManager.GetCurrentState();
        bool standing = _controller.isGrounded && (state == PlayerState.Idle || state == PlayerState.Walking || state == PlayerState.Running);
        if (!standing) { _safeNext = null; return; }
        if (_safeNext.HasValue) SafeGround = _safeNext; // half a second old, and still on his feet: not the edge he's about to step off
        _safeNext = transform.position;
    }

    /// <summary>A grab about to land: rolled through, or parried. Ask only once it would otherwise catch him.</summary>
    public bool Evades(GameObject attacker) => IsInvincibleViaRoll || (_guard != null && _guard.TryParry(attacker));

    public bool IsInvincibleViaRoll => _isRolling && (_stepping ? _rollTimer <= StepIFrames
        : _rollTimer >= iFrameStartTime && _rollTimer <= (iFrameStartTime + iFrameDuration));

    //Player Manager
    private PlayerManager _stateManager;
    #endregion
    [SerializeField] private InputActionAsset inputAsset;

    private InputActionMap _playerMap;
    private InputAction _moveAction;
    private InputAction _lookAction;

    private void Awake()
    {
        _stateManager = GetComponent<PlayerManager>();
        _controller = GetComponent<CharacterController>();
        _playerStamina = GetComponent<PlayerStamina>();
        _motionFx = gameObject.AddComponent<PlayerMotionFx>();
        _guard = gameObject.AddComponent<PlayerGuard>();
        _stats = GetComponent<PlayerStatsManager>();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ForgetSafeGround; // the last level's is nowhere in this one

        if (Camera.main != null) _cameraTransform = Camera.main.transform;

        _playerMap = inputAsset.FindActionMap("Player");
        _moveAction = _playerMap.FindAction("Move");
        _lookAction = _playerMap.FindAction("Look");

        /*InputAction rollAction = _playerMap.FindAction("Roll");
        InputAction lockOnAction = _playerMap.FindAction("LockOn");
        InputAction jumpAction = _playerMap.FindAction("Jump");

        // Subscribe to the events using the mapped actions
        _moveAction.performed += ctx => _moveInput = ctx.ReadValue<Vector2>();
        _moveAction.canceled += ctx => _moveInput = Vector2.zero;

        rollAction.started += ctx => OnRollButtonDown();
        rollAction.canceled += ctx => OnRollButtonUp();

        lockOnAction.started += ctx => ToggleLockOn();

        jumpAction.started += ctx => OnJumpInput();*/

    }

    private void OnDestroy() => UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ForgetSafeGround;
    private void ForgetSafeGround(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => SafeGround = _safeNext = null;

    private void OnMovePerformed(InputAction.CallbackContext ctx) => _moveInput = ctx.ReadValue<Vector2>();
    private void OnMoveCanceled(InputAction.CallbackContext ctx) => _moveInput = Vector2.zero;

    private void OnEnable()
    {
        _playerMap.Enable();

        // Subscribe to events explicitly
        _moveAction.performed += OnMovePerformed;
        _moveAction.canceled += OnMoveCanceled;

        _playerMap.FindAction("Roll").started += OnRollButtonDown;
        _playerMap.FindAction("Roll").canceled += OnRollButtonUp;

        _playerMap.FindAction("LockOn").started += ToggleLockOn;
        _playerMap.FindAction("Jump").started += OnJumpInput;
    }
    private void OnDisable()
    {
        _playerMap.Disable();

        _moveInput = Vector2.zero;
        _smoothSpeed = 0f;
        _horizontalVelocity = Vector3.zero;

        if (_stateManager != null)
        {
            _stateManager.SetPlayerState(PlayerState.Idle);

        }
        // THIS CURES THE MEMORY LEAK! Unsubscribe from the global asset when disabled/dead.
        _moveAction.performed -= OnMovePerformed;
        _moveAction.canceled -= OnMoveCanceled;

        _playerMap.FindAction("Roll").started -= OnRollButtonDown;
        _playerMap.FindAction("Roll").canceled -= OnRollButtonUp;

        _playerMap.FindAction("LockOn").started -= ToggleLockOn;
        _playerMap.FindAction("Jump").started -= OnJumpInput;
    }

    private void OnRollButtonDown(InputAction.CallbackContext ctx)
    {
        _isRollButtonHeld = true;
        _rollButtonHoldTimer = 0f;
        if (_guard.Worn) _guard.Press(_moveInput.magnitude > 0.1f);
    }

    private void OnRollButtonUp(InputAction.CallbackContext ctx)
    {
        _isRollButtonHeld = false;

        if (_guard.Worn)
        {
            _guard.Release(_isSprinting);
        }
        else if (!_isSprinting)
        {
            OnRollInput(); 
        }

        _isSprinting = false;
    }

    private void OnRollInput()
    {
        if(_stateManager.CanCancelAttack && _stateManager.GetCurrentState() == PlayerState.Attacking)
        {
            AttemptRoll();
            return;
        }
        if (_isRolling || _rollCooldownTimer > 0)
        {
            _hasBufferedRoll = true;
            _rollBufferTimer = bufferWindow;
        }
        else
        {
            AttemptRoll(); 
        }
    }

    private void Update()
    {
        Velocity = Vector3.zero; // until this frame's move sets it

        if (_stateManager.GetCurrentState() == PlayerState.Trapped)
        {
            HandleTrappedState();
            return;
        }

        if (!_controller.enabled) return;
        NoteSafeGround();

        _stateManager.IsLockedOn = isTargetLocked;
        _stateManager.MoveDirectionIntent = GetWorldSpaceMovementDirection();

        if (_isRollButtonHeld && !_isSprinting && !_guard.Held)
        {
            _rollButtonHoldTimer += PlayerClock.deltaTime;
            if (_rollButtonHoldTimer >= holdToSprintTime)
            {
                _isSprinting = true;
            }
        }

        //stop movement if attacking
        if(_stateManager.GetCurrentState() == PlayerState.Attacking)
        {
            if (_stateManager.CarryMomentum)
            {
                //Running and jumping attacks carry momentum
                _smoothSpeed = Mathf.Lerp(_smoothSpeed, 0f, 1f * PlayerClock.deltaTime);
                _stateManager.CurrentLungeSpeed = Mathf.Lerp(_stateManager.CurrentLungeSpeed, 0f, 15f * PlayerClock.deltaTime);
            }
            else
            {
                
                // A punch out of a walk glides to its stop rather than braking dead (at a walk's pace at most).
                _smoothSpeed = Mathf.Lerp(Mathf.Min(_smoothSpeed, walkSpeed), 0f, AttackBrake * PlayerClock.deltaTime);
                //quick lerp for normal attacks so they look like they are lunging into the attacks
                _stateManager.CurrentLungeSpeed = Mathf.Lerp(_stateManager.CurrentLungeSpeed, 0f, 15f * PlayerClock.deltaTime);
            }

            // Combine whatever is left of our momentum with the active lunge
            _horizontalVelocity = (transform.forward * _smoothSpeed) + (transform.forward * _stateManager.CurrentLungeSpeed);
            
            ApplyGravity();
            Vector3 lastVelocity = _horizontalVelocity + new Vector3(0, _velocity.y, 0);
            MoveAndSnap(lastVelocity);
            return;
        }

        if (_rollCooldownTimer > 0) _rollCooldownTimer -= PlayerClock.deltaTime;

        if (_hasBufferedRoll)
        {
            _rollBufferTimer -= PlayerClock.deltaTime;
            if (_rollBufferTimer <= 0) _hasBufferedRoll = false;
            else if (!_isRolling && _rollCooldownTimer <= 0)
            {
                _hasBufferedRoll = false;
                AttemptRoll();
            }
        }

        ApplyGravity();

        if(_stateManager.GetCurrentState() == PlayerState.Staggered)
        {
            _isRolling = false; // a hit ends the roll, otherwise the rest of it plays after the get up
            _stateManager.CurrentLungeSpeed = Mathf.Lerp(_stateManager.CurrentLungeSpeed, 0f , 2f * PlayerClock.deltaTime);
            _horizontalVelocity = transform.forward * _stateManager.CurrentLungeSpeed;
            Vector3 lastVelocity = _horizontalVelocity + new Vector3(0, _velocity.y, 0);
            MoveAndSnap(lastVelocity);
            return;
        }

        if (_isRolling)
        {
            HandleRoll();
        }
        else
        {
            HandleMovement();
        }

        Vector3 finalVelocity = _horizontalVelocity + new Vector3(0, _velocity.y, 0);
        MoveAndSnap(finalVelocity);
    }

    // Moves, then keeps the player on the ground going down stairs and slopes. Without this, walking off each step
    // counted as a fall: the landing thud played on every step and the player turned "airborne" for a moment.
    // A jump (moving up) or a real ledge (no ground within reach) still leaves the ground as before.
    private void MoveAndSnap(Vector3 velocity)
    {
        Vector3 start = transform.position;
        bool wasGrounded = _controller.isGrounded;
        _controller.Move(velocity * PlayerClock.deltaTime);

        if (wasGrounded && !_controller.isGrounded && _velocity.y <= 0f)
        {
            float reach = _controller.stepOffset + 0.2f;
            float toBottom = _controller.height * 0.5f - _controller.radius;
            Vector3 centre = transform.TransformPoint(_controller.center);
            if (Physics.SphereCast(centre, _controller.radius * 0.9f, Vector3.down, out _, toBottom + reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _controller.Move(Vector3.down * reach); // stops on the step
            }
        }

        // The controller's own velocity only covers its last Move, which after a snap is just the step down, so the
        // walk animation stopped on stairs. This is the whole frame's movement.
        Velocity = (transform.position - start) / Mathf.Max(PlayerClock.deltaTime, 0.0001f);
    }

    /// <summary>How fast the player actually moved this frame, stair snapping included. Read by AnimationBridge.</summary>
    public Vector3 Velocity { get; private set; }

    /// <summary>Forgets any speed the player had, for when something else has been moving them (a cutscene).</summary>
    public void ResetMotion()
    {
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _smoothSpeed = 0f;
        _isRolling = false;
        _hasBufferedRoll = false;
        _stateManager.CurrentLungeSpeed = 0f;
    }

    public void ApplyTrap(float duration)
    {
        _stateManager.SetPlayerState(PlayerState.Trapped);
        _currentTrapTimer = duration;
        _velocity = Vector3.zero; // Stop all momentum instantly
        _lastMashInput = Vector2.zero; // Reset mash tracking

        _isRolling = false; 
        
        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null) 
        {
            anim.SetTrigger("HitReaction"); 
        }
        
        // Optional: Trigger a struggle animation here!
        // _animator.SetTrigger("Grabbed");
    }

    private void HandleTrappedState()
    {
        _currentTrapTimer -= PlayerClock.deltaTime;
        Vector2 currentInput = _moveAction.ReadValue<Vector2>();
        
        if (Vector2.Distance(currentInput, _lastMashInput) > 0.8f)
        {
            _currentTrapTimer -= mashReductionAmount;
            _lastMashInput = currentInput;            
        }

        if (_currentTrapTimer <= 0)
        {
            _stateManager.SetPlayerState(PlayerState.Idle);
            
            // Optional: Trigger a break-free animation
            // _animator.SetTrigger("EscapeGrab");
        }
    }

    private void LateUpdate()
    {
        // Read the continuous mouse/stick delta
        _cameraInput = _lookAction.ReadValue<Vector2>();

        // Check if the current input is coming from a mouse
        if (_lookAction.activeControl != null)
        {
            _isMouseInput = _lookAction.activeControl.device.name == "Mouse";
        }

        // Feed the input and the device type to our Camera script
        if (PlayerCamera.Instance != null)
        {
            PlayerCamera.Instance.HandleAllCameraActions(_cameraInput, _isMouseInput);
        }
    }  

    private void HandleMovement()
    {
        PlayerState currentState = _stateManager.GetCurrentState();
        bool isHealing = (currentState == PlayerState.Healing);
        bool isGuarding = Guarding;

        if(!_controller.isGrounded && !isHealing) _stateManager.SetPlayerState(PlayerState.Airborne);

        if (!_controller.isGrounded)
        {
            if (_moveInput.magnitude > 0.1f)
            {
                // Calculate camera-relative input direction
                Vector3 camFwd = _cameraTransform.forward;
                Vector3 camRt = _cameraTransform.right;
                camFwd.y = 0; camRt.y = 0;
                camFwd.Normalize(); camRt.Normalize();
                
                Vector3 airMoveDir = (camFwd * _moveInput.y + camRt * _moveInput.x).normalized;

                // Add a small amount of velocity in the air
                float airAcceleration = 12f; 
                _horizontalVelocity += airMoveDir * (airAcceleration * PlayerClock.deltaTime);

                // Cap speed so they can't infinitely accelerate
                float currentMaxSpeed = Mathf.Max(_smoothSpeed, walkSpeed); 
                if (_horizontalVelocity.magnitude > currentMaxSpeed)
                {
                    _horizontalVelocity = _horizontalVelocity.normalized * currentMaxSpeed;
                }

                // Sync the smooth speed so landing transitions seamlessly without weird hitches
                _smoothSpeed = _horizontalVelocity.magnitude;

                // Allow the character model to face the new direction
                if (!isTargetLocked)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(airMoveDir), rotationSpeed * PlayerClock.deltaTime);
                }
            }
            return; // Skip grounded logic
        }

        if (_moveInput.magnitude < 0.1f) 
        {
            _smoothSpeed = Mathf.Lerp(_smoothSpeed, 0f, 10f * PlayerClock.deltaTime);
            _horizontalVelocity = Vector3.zero; // Stop horizontal movement
            if(_controller.isGrounded && !isHealing && !isGuarding) _stateManager.SetPlayerState(PlayerState.Idle);
            return;
        }

        bool actualSprint = _isSprinting && _moveInput.magnitude > 0.1f && !isHealing && !Aiming && !isGuarding && !Casting;

        if (actualSprint && _stateManager.IsInCombat)
        {
            if (_playerStamina.HasEnoughStamina(sprintStaminaDrainRate * PlayerClock.deltaTime))
            {
                _playerStamina.ConsumeStamina(sprintStaminaDrainRate * PlayerClock.deltaTime);
            }
            else
            {
                // Force the player to stop sprinting if they run out of stamina
                actualSprint = false;
                _isSprinting = false; 
            }
        }

        if (_controller.isGrounded && !isHealing && !isGuarding)
        {
            _stateManager.SetPlayerState(actualSprint ? PlayerState.Running : PlayerState.Walking);
        }


        Vector3 camForward = _cameraTransform.forward;
        Vector3 camRight = _cameraTransform.right;
        camForward.y = 0;
        camRight.y = 0;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDir = (camForward * _moveInput.y + camRight * _moveInput.x).normalized;

        if ((isTargetLocked || Aiming || isGuarding || Casting) && !actualSprint)
        {
            if (camForward != Vector3.zero)
            {
                Quaternion strafeRotation = Quaternion.LookRotation(camForward);
                transform.rotation = Quaternion.Slerp(transform.rotation, strafeRotation, strafeTurnSpeed * PlayerClock.deltaTime);
            }
        }
        else 
        {
            if (moveDir != Vector3.zero) 
            {
                Quaternion targetRotation = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * PlayerClock.deltaTime);
            }
        }

        _targetSpeed = actualSprint ? sprintSpeed : walkSpeed;

        if(isHealing) _targetSpeed = walkSpeed * 0.65f;
        if (Aiming) _targetSpeed = walkSpeed * AimSpeedScale;
        if (isGuarding) _targetSpeed = walkSpeed * GuardSpeedScale;
        _smoothSpeed = Mathf.Lerp(_smoothSpeed, _targetSpeed, 10f * PlayerClock.deltaTime);
        
        // Save the speed instead of moving directly
        _horizontalVelocity = moveDir * _smoothSpeed;
    }

#region Rolling
    private void AttemptRoll()
    {
        if (_guard.Worn) return; // a roll buffered just as the gauntlets were swapped

        PlayerState currentState = _stateManager.GetCurrentState();
        bool overrideRoll = _stateManager.CanRoll;
        bool isNormalRoll = (currentState == PlayerState.Idle || currentState == PlayerState.Walking || currentState == PlayerState.Running);
        bool isCombatCancel = (currentState == PlayerState.Attacking && _stateManager.CanCancelAttack);
        bool rollStop = (currentState == PlayerState.Trapped);

        if (rollStop) return;

        if(!isNormalRoll && !isCombatCancel && !overrideRoll) {
            return;
        }

        if(isNormalRoll)
        {
            if(_isRolling || _rollCooldownTimer > 0 || !_controller.isGrounded) return;
        }
        else if(overrideRoll)
        {
            Debug.Log("Override Roll Activated");
            //if(!_controller.isGrounded) return;
        }
        else if(isCombatCancel)
        {
          if(!_controller.isGrounded) return;
        }

        _stepping = _stats.WornStyle(GauntletStyle.Swift) != null;
        float cost = _stepping ? StepStaminaCost : rollStaminaCost;
        if (_stateManager.IsInCombat)
        {
            if (!_playerStamina.HasEnoughStamina(cost)) return; // Fail roll
            _playerStamina.ConsumeStamina(cost);
        }

        _hasBufferedRoll = false;
        _isRolling = true;
        _rollTimer = 0f;
        _rollHold = 0f;
        
        _stateManager.SetPlayerState(PlayerState.Dodging);
        _rollCooldownTimer = _stepping ? StepSeconds + StepCooldown : rollDuration + rollCooldown;

        if(isCombatCancel) _stateManager.RequestBufferClear = true;

        bool backward = _moveInput.magnitude <= 0.1f;
        if (!backward)
        {
            Vector3 camForward = _cameraTransform.forward;
            Vector3 camRight = _cameraTransform.right;
            camForward.y = 0;
            camRight.y = 0;
            _rollDirection = (camForward * _moveInput.y + camRight * _moveInput.x).normalized;
        }
        else
        {
            _rollDirection = -transform.forward;
        }

        if (_stepping)
        {
            QuickStep(backward);
            return;
        }

        if (TryGetComponent<AnimationBridge>(out var animBridge))
        {
            animBridge.PlayRoll(backward);
        }

        _motionFx.PlayRoll(_rollDirection);
    }

    // Facing the fight (locked on, aiming) he steps any way without turning; otherwise he turns into it, or hops back.
    private void QuickStep(bool backward)
    {
        LastStep = PlayerClock.time;
        if (!backward && !isTargetLocked && !Aiming) transform.rotation = Quaternion.LookRotation(_rollDirection);
        Vector3 local = transform.InverseTransformDirection(_rollDirection);
        if (TryGetComponent<AnimationBridge>(out var animBridge)) animBridge.PlayStep(local);
        StepGhosts.Play(this, StepSeconds);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Player/Player_Roll", transform.position);
    }

    private void HandleRoll()
    {
        _rollTimer += PlayerClock.deltaTime;
        _stateManager.CanRoll = false; //Set back to false cause should only be used for animation breaking
        
        float normalizedTime = _rollTimer / RollSeconds;
        float currentCurveValue = rollSpeedCurve.Evaluate(normalizedTime);
        float currentSpeed = currentCurveValue * (_stepping ? StepSpeed : rollDistanceMultiplier);

        // Save the speed instead of moving directly
        _horizontalVelocity = _rollDirection * currentSpeed;
        
        if (!_stepping && _rollDirection != -transform.forward && _rollDirection != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(_rollDirection);
        }

        // Early Roll Cancel for smooth running / smooth attack. A fireball spin runs its course instead.
        bool spinning = _stateManager.ThrowQueued;

        if (!spinning && normalizedTime >= _combatRollCancel && _stateManager.HasBufferedAttack)
        {
            ExitRollEarly();
            return;
        }
        if (!spinning && normalizedTime >= _moveRollCancel && _moveInput.magnitude > 0.1f)
        {
            ExitRollEarly();
            _targetSpeed = _isSprinting ? sprintSpeed : walkSpeed;
            _smoothSpeed = _targetSpeed;
            return;
        }

        if (_rollTimer >= Mathf.Max(RollSeconds, _rollHold))
        {
            _isRolling = false;
            _stateManager.SetPlayerState(PlayerState.Idle);
            // The spin's state goes back to locomotion by itself, once it's done.
            if (!spinning && TryGetComponent<AnimationBridge>(out var animBridge))
            {
                animBridge.BackToLocomotion();
            }
        }
    }

    private void ExitRollEarly()
    {
        _isRolling = false;
        _stateManager.SetPlayerState(PlayerState.Idle); //
        
        if (TryGetComponent<AnimationBridge>(out var animBridge))
        {
            animBridge.BackToLocomotion();
        }
    }
#endregion

//combat Helper funciton
    public Vector3 GetWorldSpaceMovementDirection()
    {
        if(_moveInput.magnitude < 0.1f) return Vector3.zero;

        Vector3 camForward = _cameraTransform.forward;
        Vector3 camRight = _cameraTransform.right;
        camForward.y = 0;
        camRight.y = 0;

        return (camForward * _moveInput.y + camRight * _moveInput.x).normalized;
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded) 
        {
            if (_velocity.y < -6f) FMODUnity.RuntimeManager.PlayOneShot("event:/Player/Player_Land"); // still holds the falling speed on the first grounded frame

            _coyoteTimeCounter = coyoteTime; // Reset coyote time when on the ground

            if (_velocity.y <= 0) 
            {
                _velocity.y = -2f; 
            }
        }
        else
        {
            _coyoteTimeCounter -= PlayerClock.deltaTime; // Tick down when in the air
        }

        _velocity.y += gravity * gravityMultiplier * PlayerClock.deltaTime;
    }
    
    private void ToggleLockOn(InputAction.CallbackContext ctx)
    {
        if (PlayerCamera.Instance == null) return;

        if (isTargetLocked)
        {
            // We are already locked on, so unlock
            isTargetLocked = false;
            PlayerCamera.Instance.ClearLockOnTarget();
        }
        else
        {
            // Try to find a target. If the camera finds one, set our state to locked on!
            if (PlayerCamera.Instance.FindLockOnTarget())
            {
                isTargetLocked = true;
            }
        }
    }

    private void OnJumpInput(InputAction.CallbackContext ctx)
    {
        PlayerState currentState = _stateManager.GetCurrentState();

        //check if can jump
        if(currentState == PlayerState.Trapped) return;

        // Allow jumping from standard ground states, OR if airborne but still within the coyote window
        bool canJump = (currentState == PlayerState.Idle || 
                        currentState == PlayerState.Walking ||
                        currentState == PlayerState.Running ||
                        (currentState == PlayerState.Airborne && _coyoteTimeCounter > 0f));

        if (_coyoteTimeCounter > 0f && canJump)
        {
            if (_stateManager.IsInCombat)
            {
                if (!_playerStamina.HasEnoughStamina(jumpStaminaCost)) return; // Fail jump
                _playerStamina.ConsumeStamina(jumpStaminaCost);
            }

            // Physics formula for jump height
            _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity * gravityMultiplier);

            // Set counter to 0 so the player can't double jump in the air
            _coyoteTimeCounter = 0f;
            FMODUnity.RuntimeManager.PlayOneShot("event:/Player/Player_Jump");

            _stateManager.SetPlayerState(PlayerState.Airborne);

            if (TryGetComponent<AnimationBridge>(out var animBridge))
            {
                animBridge.TriggerJump();
            }
        }
    }
}