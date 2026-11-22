using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCamera : MonoBehaviour
{
    public static PlayerCamera Instance;

    #region References
    [Header("References")]
    public Transform playerTarget;
    public Transform cameraPivotTransform;
    public Camera cameraObject;
    #endregion

    #region Core Settings
    [Header("Camera Settings")]
    public float cameraSmoothSpeed = 1f;
    public float leftAndRightRotationSpeed = 220f;
    public float upAndDownRotationSpeed = 220f;
    public float minimumPivot = -30f;
    public float maximumPivot = 60f;
    public float cameraCollisionRadius = 0.2f;
    public LayerMask collideWithLayers;

    [Header("Device Sensitivity")]
    [Tooltip("Multiplier for mouse pixel delta.")]
    [Range(0.1f, 2f)]
    [SerializeField] private float mouseSensitivityMultiplier = 0.15f;
    
    [Tooltip("Multiplier for the controller right stick. Leave at 1 for default.")]
    [Range(0.1f, 5f)]
    public float controllerSensitivityMultiplier = 1f;

    [Header("Follow Settings (Velocity Lag)")]
    [Tooltip("How tight the camera is when standing still or walking.")]
    public float baseSmoothTime = 0.1f;
    [Tooltip("How much the camera drags behind when sprinting SIDEWAYS.")]
    public float maxSmoothTimeSideways = 0.4f;
    [Tooltip("How much the camera drags behind when sprinting FORWARD/BACKWARD. Keep this lower")]
    public float maxSmoothTimeForward = 0.15f;
    [Tooltip("How smoothly the camera transitions between tight and relaxed.")]
    public float lagTransitionSpeed = 3f;
    #endregion

    #region Lock-On & Framing Settings
    [Header("Lock-On Settings")]
    public Transform currentLockOnTarget;
    public LayerMask enemyLayer;
    [Tooltip("The layers that block the camera's line of sight (e.g., Ground, Default).")]
    public LayerMask environmentLayer;
    public float maximumLockOnDistance = 30f;
    public float lockOnTrackingSpeed = 15f; // How fast the camera snaps to the enemy
    [Tooltip("How long an enemy can hide behind a wall before the lock-on breaks.")]
    public float timeBeforeLockOnBreaks = 3f;

    [Header("Target Switching")]
    [Tooltip("How far the controller stick must be pushed to switch targets (0 to 1).")]
    public float controllerSwitchThreshold = 0.5f;
    [Tooltip("How fast the mouse must be flicked to switch targets (pixels per frame).")]
    public float mouseSwitchThreshold = 30.0f;
    [Tooltip("How long to wait before allowing another switch (prevents rapid-fire skipping).")]
    public float targetSwitchCooldown = 0.3f;

    [Header("Dynamic Framing")]
    [Tooltip("Maximum downward angle when locked on to prevent bird's eye view.")]
    public float maximumLockOnDownAngle = 25f;
    [Tooltip("The distance considered 'point blank' for framing.")]
    public float closeFramingDistance = 2f;
    [Tooltip("The distance considered 'max range' for framing.")]
    public float farFramingDistance = 15f;
    [Tooltip("How high the camera looks when point-blank (Forces reticle up).")]
    public float closeVerticalOffset = -0.25f;
    [Tooltip("How high the camera looks when far away.")]
    public float farVerticalOffset = -1.0f;
    [Tooltip("How much the camera physically drops toward the floor when point-blank.")]
    public float closePivotHeight = 1.0f; 

    [Header("UI Settings")]
    public GameObject lockOnReticle;
    [Tooltip("Pushes the reticle up so it targets the chest/head instead of the feet.")]
    public float targetHeightOffset = 1.5f;
    #endregion

    #region Internal State Variables
    private Vector3 _cameraVelocity;
    private Vector3 _cameraObjectPosition;
    private float _leftAndRightLookAngle;
    private float _upAndDownLookAngle;
    private float _cameraZPosition;
    private float _targetCameraZPosition;
    private Vector2 _cameraInput;
    
    private float _lostSightTimer = 0f;
    private bool _isCameraLockedOn;
    private float _switchTimer;
    
    private float _currentSmoothTime;
    private Vector3 _previousTargetPosition;
    private float _originalPivotHeight;
    #endregion

    #region Hit Nudge
    [Header("Hit Nudge")]
    [Tooltip("How fast a hit nudge settles. Higher = snappier.")]
    [SerializeField] private float kickRecovery = 16f;
    private Vector2 _kickOffset;
    private float _kickRoll;

    /// <summary>
    /// A small camera knock for hits. The camera dips and slides a little with the direction of the hit,
    /// rolls a touch, and settles back within about a fifth of a second.
    /// </summary>
    public void Kick(Vector3 worldDirection, float magnitude)
    {
        if (cameraObject == null) return;

        worldDirection.y = 0f;
        Vector3 local = cameraObject.transform.InverseTransformDirection(worldDirection.normalized);
        _kickOffset += new Vector2(local.x * magnitude * 0.6f, -magnitude);
        _kickOffset = Vector2.ClampMagnitude(_kickOffset, 0.25f);
        _kickRoll = Mathf.Clamp(_kickRoll + Random.Range(-1f, 1f) * magnitude * 12f, -3f, 3f);
    }

    private void ApplyKick()
    {
        float settle = 1f - Mathf.Exp(-kickRecovery * Time.unscaledDeltaTime);
        _kickOffset = Vector2.Lerp(_kickOffset, Vector2.zero, settle);
        _kickRoll = Mathf.Lerp(_kickRoll, 0f, settle);

        // x/y only: HandleCollisions rebuilds the local position every frame, so nothing accumulates.
        cameraObject.transform.localPosition += new Vector3(_kickOffset.x, _kickOffset.y, 0f);
        cameraObject.transform.localRotation = Quaternion.Euler(0f, 0f, _kickRoll);
    }
    #endregion

    #region Setup & Public Methods
    private void Awake()
    {
        if (Instance == null) 
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            if (this.lockOnReticle != null) Instance.lockOnReticle = this.lockOnReticle;
            if (this.playerTarget != null) Instance.playerTarget = this.playerTarget;
            
            // Snap the surviving camera to the new player immediately
            Instance.SnapToTarget(); 
            
            Destroy(gameObject);
            return;
        }
    }

    private bool _initialised;

    private void Start()
    {
        Initialise();
    }

    // Reads the camera's authored layout once. The spawn effect can frame the camera before this
    // object's own Start has run, and SnapToTarget would otherwise overwrite the authored distance.
    private void Initialise()
    {
        if (_initialised) return;
        _initialised = true;

        _cameraZPosition = cameraObject.transform.localPosition.z;

        if (playerTarget != null)
            _previousTargetPosition = playerTarget.position;

        if (cameraPivotTransform != null)
            _originalPivotHeight = cameraPivotTransform.localPosition.y;
    }

    private void Update()
    {
        if (playerTarget == null)
        {
            GameObject newPlayer = GameObject.FindGameObjectWithTag("Player");
            if (newPlayer != null)
            {
                playerTarget = newPlayer.transform;
                SnapToTarget();
            }
        }
        
        if (_switchTimer > 0)
        {
            _switchTimer -= PlayerClock.deltaTime;
        }
    }

    public void SetMouseSensitivity(float newSensitivity)
    {
        mouseSensitivityMultiplier = newSensitivity;
    }

    public void SetControllerSensitivity(float newSensitivity)
    {
        controllerSensitivityMultiplier = newSensitivity;
    }

    public void SnapToTarget()
    {
        Initialise();

        if (playerTarget != null)
        {
            // Teleport the camera base
            transform.position = playerTarget.position;
            _previousTargetPosition = playerTarget.position;
            
            // Kill leftover momentum
            _cameraVelocity = Vector3.zero;
            
            // Reset collision depth to prevent getting stuck in walls
            _cameraObjectPosition = cameraObject.transform.localPosition;
            _cameraObjectPosition.z = _cameraZPosition;
            cameraObject.transform.localPosition = _cameraObjectPosition;
            _targetCameraZPosition = _cameraZPosition;
            
            // Break lock-on so the camera doesn't violently snap its rotation
            ClearLockOnTarget();
        }
    }

    /// <summary>
    /// Frames a freshly spawned player: follows its CameraTarget child (the camera's authored
    /// height), snaps onto it and faces the same way the player does.
    /// </summary>
    public void FocusOn(Transform player, bool resetRotation = true)
    {
        Transform cameraTarget = null;
        foreach (Transform t in player.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "CameraTarget") { cameraTarget = t; break; }
        }
        playerTarget = cameraTarget != null ? cameraTarget : player;

        SnapToTarget();
        if (resetRotation) ResetRotation();
    }

    /// <summary>Sets where the camera looks (applied on the next HandleAllCameraActions). Positive pitch looks down.</summary>
    public void SetLookAngles(float yaw, float pitch)
    {
        _leftAndRightLookAngle = yaw;
        _upAndDownLookAngle = Mathf.Clamp(pitch, minimumPivot, maximumPivot);
    }

    public void ResetRotation()
    {
        if (playerTarget != null)
        {
            _leftAndRightLookAngle = playerTarget.eulerAngles.y;
            _upAndDownLookAngle = 0; // Look level
        }
    }
    #endregion

    #region Main Update Loop
    public void HandleAllCameraActions(Vector2 input, bool isMouseInput = false)
    {
        if (PlayerClock.deltaTime == 0f) return;

        Initialise();
        _cameraInput = input;

        // Tick down the target switch cooldown every frame
        if (_switchTimer > 0)
        {
            _switchTimer -= PlayerClock.deltaTime;
        }

        if (playerTarget != null)
        {
            HandleFollowTarget();
            HandleTargetDisconnection(); 
            HandleTargetSwitching(input, isMouseInput); 
            CheckTargetLineOfSight();
            HandleRotations(isMouseInput);
            HandleCollisions();
            ApplyKick();
            HandleLockOnUI();
        }
    }
    #endregion

    #region Movement & Collision
    private void HandleFollowTarget()
    {
        Vector3 targetMovementDelta = playerTarget.position - _previousTargetPosition;
        float currentTargetSpeed = targetMovementDelta.magnitude / PlayerClock.deltaTime;
        float speedPercent = Mathf.Clamp01(currentTargetSpeed / 9f); 

        Vector3 moveDirection = targetMovementDelta.normalized;
        float forwardAlignment = Mathf.Abs(Vector3.Dot(transform.forward, moveDirection));

        float dynamicMaxSmoothTime = Mathf.Lerp(maxSmoothTimeSideways, maxSmoothTimeForward, forwardAlignment);
        float desiredSmoothTime = Mathf.Lerp(baseSmoothTime, dynamicMaxSmoothTime, speedPercent);

        _currentSmoothTime = Mathf.Lerp(_currentSmoothTime, desiredSmoothTime, lagTransitionSpeed * PlayerClock.deltaTime);
        transform.position = Vector3.SmoothDamp(transform.position, playerTarget.position, ref _cameraVelocity, _currentSmoothTime, Mathf.Infinity, PlayerClock.deltaTime);

        _previousTargetPosition = playerTarget.position;
    }

    #region Over the shoulder (bow aiming)
    [Header("Aiming")]
    [Tooltip("How far right the camera sits while aiming, so the player isn't in the way of the crosshair.")]
    [SerializeField] private float aimShoulder = 0.85f;
    [Tooltip("Aiming pulls the camera in to this fraction of its usual distance.")]
    [SerializeField] private float aimDistanceScale = 0.6f;
    [Tooltip("Degrees of field of view a full draw takes away (a slight zoom).")]
    [SerializeField] private float drawZoom = 8f;

    /// <summary>0 = normal, 1 = over the right shoulder. Set by the bow; eased here.</summary>
    [System.NonSerialized] public float AimTarget;
    /// <summary>How far a shot is drawn (0-1): the view narrows a little as it's drawn.</summary>
    [System.NonSerialized] public float DrawTarget;
    private float _aim, _draw, _baseFov = -1f;

    private void ApplyAim()
    {
        float step = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        _aim = Mathf.Lerp(_aim, AimTarget, step);
        _draw = Mathf.Lerp(_draw, DrawTarget * AimTarget, step);
        if (_baseFov < 0f) _baseFov = cameraObject.fieldOfView;
        cameraObject.fieldOfView = _baseFov - drawZoom * _draw;
    }
    #endregion

    private void HandleCollisions()
    {
        ApplyAim();
        _targetCameraZPosition = _cameraZPosition * Mathf.Lerp(1f, aimDistanceScale, _aim);
        // The shoulder offset, short of any wall on that side.
        float shoulder = aimShoulder * _aim;
        if (shoulder > 0.01f && Physics.SphereCast(cameraPivotTransform.position, cameraCollisionRadius, cameraPivotTransform.right,
                out RaycastHit side, shoulder, collideWithLayers))
        {
            shoulder = Mathf.Max(0f, side.distance - cameraCollisionRadius);
        }
        _cameraObjectPosition.x = shoulder;
        RaycastHit hit;
        Vector3 direction = cameraObject.transform.position - cameraPivotTransform.position;
        direction.Normalize();

        if (Physics.SphereCast(cameraPivotTransform.position, cameraCollisionRadius, direction, out hit, Mathf.Abs(_targetCameraZPosition), collideWithLayers))
        {
            float distanceFromHitObject = Vector3.Distance(cameraPivotTransform.position, hit.point);
            _targetCameraZPosition = -(distanceFromHitObject - cameraCollisionRadius);
        }

        if (Mathf.Abs(_targetCameraZPosition) < cameraCollisionRadius)
        {
            _targetCameraZPosition = -cameraCollisionRadius;
        }

        _cameraObjectPosition.z = Mathf.Lerp(cameraObject.transform.localPosition.z, _targetCameraZPosition, 0.2f);
        cameraObject.transform.localPosition = _cameraObjectPosition;
    }
    #endregion

    #region Rotation
    private void HandleRotations(bool isMouseInput)
    {
        // LOCK ON ROTATION
        if (currentLockOnTarget != null)
        {
            Vector3 enemyPosition = GetLockOnTargetPosition(currentLockOnTarget);
            Vector3 playerPosition = playerTarget.position;

            float distanceToTarget = Vector3.Distance(playerPosition, enemyPosition);
            float distancePercent = Mathf.InverseLerp(closeFramingDistance, farFramingDistance, distanceToTarget);

            float dynamicVerticalOffset = Mathf.Lerp(closeVerticalOffset, farVerticalOffset, distancePercent);
            float dynamicPivotHeight = Mathf.Lerp(closePivotHeight, _originalPivotHeight, distancePercent);

            // Adjust pivot height dynamically based on distance
            Vector3 lockOnPivotPos = cameraPivotTransform.localPosition;
            lockOnPivotPos.y = Mathf.Lerp(lockOnPivotPos.y, dynamicPivotHeight, 5f * PlayerClock.deltaTime);
            cameraPivotTransform.localPosition = lockOnPivotPos;

            Vector3 lookAtPoint = Vector3.Lerp(playerPosition, enemyPosition, 0.7f);
            lookAtPoint.y += dynamicVerticalOffset;

            Vector3 targetDirection = lookAtPoint - transform.position;
            targetDirection.Normalize();
            targetDirection.y = 0; 

            if (targetDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, lockOnTrackingSpeed * PlayerClock.deltaTime);
            }

            Vector3 pivotDirection = lookAtPoint - cameraPivotTransform.position;
            pivotDirection.Normalize();

            if (pivotDirection != Vector3.zero)
            {
                Quaternion pivotTargetRotation = Quaternion.LookRotation(pivotDirection);
                Vector3 eulerAngle = pivotTargetRotation.eulerAngles;

                // Convert the 0-360 angle to -180 to 180 to clamp it easily
                float pitch = eulerAngle.x;
                if (pitch > 180f) pitch -= 360f; 

                // Clamp the downward tilt to new maximum value
                pitch = Mathf.Clamp(pitch, minimumPivot, maximumLockOnDownAngle);

                eulerAngle.x = pitch;
                eulerAngle.y = 0;
                eulerAngle.z = 0;

                cameraPivotTransform.localRotation = Quaternion.Slerp(cameraPivotTransform.localRotation, Quaternion.Euler(eulerAngle), lockOnTrackingSpeed * PlayerClock.deltaTime);
            }

            _leftAndRightLookAngle = transform.eulerAngles.y;
            float currentPivotX = cameraPivotTransform.localEulerAngles.x;
            if (currentPivotX > 180) currentPivotX -= 360; 
            _upAndDownLookAngle = currentPivotX;
            
            return; 
        }

        // NORMAL ROTATION
        
        // FIX: Smoothly return the pivot back to its original height when not locked on!
        Vector3 normalPivotPos = cameraPivotTransform.localPosition;
        if (Mathf.Abs(normalPivotPos.y - _originalPivotHeight) > 0.001f)
        {
            normalPivotPos.y = Mathf.Lerp(normalPivotPos.y, _originalPivotHeight, 5f * PlayerClock.deltaTime);
            cameraPivotTransform.localPosition = normalPivotPos;
        }

        float leftRightRotationAmount = 0f;
        float upDownRotationAmount = 0f;

        if (isMouseInput)
        {
            float baseMouseScalar = 0.1f; 
            leftRightRotationAmount = _cameraInput.x * mouseSensitivityMultiplier * baseMouseScalar;
            upDownRotationAmount = _cameraInput.y * mouseSensitivityMultiplier * baseMouseScalar;
        }
        else
        {
            leftRightRotationAmount = _cameraInput.x * leftAndRightRotationSpeed * controllerSensitivityMultiplier * PlayerClock.deltaTime;
            upDownRotationAmount = _cameraInput.y * upAndDownRotationSpeed * controllerSensitivityMultiplier * PlayerClock.deltaTime;
        }

        _leftAndRightLookAngle += leftRightRotationAmount;
        _upAndDownLookAngle -= upDownRotationAmount;
        _upAndDownLookAngle = Mathf.Clamp(_upAndDownLookAngle, minimumPivot, maximumPivot);

        Vector3 cameraRotation = Vector3.zero;
        cameraRotation.y = _leftAndRightLookAngle;
        transform.rotation = Quaternion.Euler(cameraRotation);

        cameraRotation = Vector3.zero;
        cameraRotation.x = _upAndDownLookAngle;
        cameraPivotTransform.localRotation = Quaternion.Euler(cameraRotation);
    }
    #endregion

    #region Lock-On System
    public bool FindLockOnTarget()
    {
        Collider[] colliders = Physics.OverlapSphere(playerTarget.position, maximumLockOnDistance, enemyLayer);
        
        float bestScore = Mathf.Infinity;
        Transform bestTarget = null;
        Vector2 screenCenter = new Vector2(Screen.width / 2f, Screen.height / 2f);

        foreach (Collider collider in colliders)
        {
            Transform potentialTarget = collider.transform;
            Vector3 targetPos = GetLockOnTargetPosition(potentialTarget); 
            Vector3 screenPos = cameraObject.WorldToScreenPoint(targetPos);

            if (screenPos.z > 0)
            {
                Vector3 origin = cameraObject.transform.position;
                Vector3 directionToTarget = targetPos - origin;
                float distanceToTarget = directionToTarget.magnitude;

                if (Physics.Raycast(origin, directionToTarget, out RaycastHit hit, distanceToTarget, environmentLayer)) continue; 

                float worldDistance = Vector3.Distance(playerTarget.position, potentialTarget.position);
                float screenDistance = Vector2.Distance(screenCenter, new Vector2(screenPos.x, screenPos.y));
                float targetScore = screenDistance + (worldDistance * 10f); 

                if (targetScore < bestScore)
                {
                    bestScore = targetScore;
                    bestTarget = potentialTarget;
                }
            }
        }

        if (bestTarget != null)
        {
            currentLockOnTarget = bestTarget;
            _isCameraLockedOn = true;
            if (lockOnReticle != null) lockOnReticle.SetActive(true);
            return true; 
        }

        return false; 
    }

    public void ClearLockOnTarget()
    {
        currentLockOnTarget = null;
        _isCameraLockedOn = false;
        _lostSightTimer = 0f; 
        
        if (lockOnReticle != null) lockOnReticle.SetActive(false);

        PlayerMovement pm = playerTarget.GetComponentInParent<PlayerMovement>();
        if (pm != null)
        {
            pm.isTargetLocked = false;
        }
    }

    private void HandleLockOnUI()
    {
        if (lockOnReticle != null && LockOnPoint(out _, out Vector3 targetScreenPos))
        {
            lockOnReticle.transform.position = targetScreenPos;
        }
    }

    /// <summary>
    /// The point the lock-on reticle marks on the locked-on enemy, in the world and on the screen (screen pixels,
    /// allowing for the low-res render texture). False when nothing is locked on. The bow aims here.
    /// </summary>
    public bool LockOnPoint(out Vector3 world, out Vector3 screen)
    {
        world = screen = Vector3.zero;
        if (currentLockOnTarget == null) return false;

        world = GetLockOnTargetPosition(currentLockOnTarget);
        screen = cameraObject.WorldToScreenPoint(world);
        if (cameraObject.targetTexture != null)
        {
            screen.x *= (float)Screen.width / cameraObject.targetTexture.width;
            screen.y *= (float)Screen.height / cameraObject.targetTexture.height;
        }
        return true;
    }

    private void HandleTargetSwitching(Vector2 input, bool isMouseInput)
    {
        if (currentLockOnTarget == null) return;
        if (_switchTimer > 0) return;

        float currentThreshold = isMouseInput ? mouseSwitchThreshold : controllerSwitchThreshold;

        bool flickedLeft = input.x < -currentThreshold;
        bool flickedRight = input.x > currentThreshold;

        if (!flickedLeft && !flickedRight) return;

        Collider[] colliders = Physics.OverlapSphere(playerTarget.position, maximumLockOnDistance, enemyLayer);
        Transform bestTarget = null;
        float shortestDistance = Mathf.Infinity;
        Vector3 currentTargetScreenPos = cameraObject.WorldToScreenPoint(currentLockOnTarget.position);

        foreach (Collider collider in colliders)
        {
            Transform potentialTarget = collider.transform;
            if (potentialTarget == currentLockOnTarget) continue;

            Vector3 potentialTargetScreenPos = cameraObject.WorldToScreenPoint(potentialTarget.position);

            if (potentialTargetScreenPos.z > 0) 
            {
                Vector3 origin = cameraObject.transform.position;
                Vector3 targetCenter = collider.bounds.center;
                Vector3 directionToTarget = targetCenter - origin;
                
                if (Physics.Raycast(origin, directionToTarget, out RaycastHit hit, directionToTarget.magnitude, environmentLayer)) continue;

                float distanceFromCurrentTarget = Vector2.Distance(currentTargetScreenPos, potentialTargetScreenPos);

                if (flickedLeft && potentialTargetScreenPos.x < currentTargetScreenPos.x)
                {
                    if (distanceFromCurrentTarget < shortestDistance)
                    {
                        shortestDistance = distanceFromCurrentTarget;
                        bestTarget = potentialTarget;
                    }
                }
                else if (flickedRight && potentialTargetScreenPos.x > currentTargetScreenPos.x)
                {
                    if (distanceFromCurrentTarget < shortestDistance)
                    {
                        shortestDistance = distanceFromCurrentTarget;
                        bestTarget = potentialTarget;
                    }
                }
            }
        }

        if (bestTarget != null)
        {
            currentLockOnTarget = bestTarget;
            _switchTimer = targetSwitchCooldown;
        }
    }
    
    private void CheckTargetLineOfSight()
    {
        if (currentLockOnTarget == null)
        {
            _lostSightTimer = 0f;
            return;
        }

        Vector3 lockOnTargetPosition = GetLockOnTargetPosition(currentLockOnTarget);
        Vector3 origin = cameraObject.transform.position;
        Vector3 directionToTarget = lockOnTargetPosition - origin;

        if (Physics.Raycast(origin, directionToTarget, out RaycastHit hit, directionToTarget.magnitude, environmentLayer))
        {
            _lostSightTimer += PlayerClock.deltaTime;
            if (_lostSightTimer >= timeBeforeLockOnBreaks)
            {
                ClearLockOnTarget();
            }
        }
        else
        {
            _lostSightTimer = 0f;
        }
    }

    private Vector3 GetLockOnTargetPosition(Transform target)
    {
        if (target == null) return Vector3.zero;

        Collider targetCollider = target.GetComponent<Collider>();
        if (targetCollider != null)
        {
            return targetCollider.bounds.center + (Vector3.up * (targetCollider.bounds.extents.y * 0.5f));
        }

        return target.position + (Vector3.up * targetHeightOffset);
    }

    private void HandleTargetDisconnection()
    {
        if (_isCameraLockedOn)
        {
            bool targetIsDead = currentLockOnTarget == null || 
                                !currentLockOnTarget.gameObject.activeInHierarchy || 
                                !currentLockOnTarget.GetComponent<Collider>().enabled;

            if (targetIsDead)
            {
                bool foundNewTarget = FindLockOnTarget();
                if (!foundNewTarget)
                {
                    ClearLockOnTarget();
                }
            }
        }
    }
    #endregion
}