using UnityEngine;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(NavMeshAgent))]
public abstract partial class BaseEnemy : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] protected float maxHealth = 100f;
    public float currentHealth;

    [Header("Rewards")]
    [Tooltip("How much xp this specific enemy drops")]
    [SerializeField] protected float xpValue;

    [Header("Movement")]
    [SerializeField] protected float chaseSpeed = 4f;
    [SerializeField] protected float attackRange = 2f;
    [SerializeField] protected float chargeSpeed = 5f;
    [SerializeField] protected float chargeStopDistance = 2f;

    [Header("Idle Wandering")]
    [SerializeField] private bool enableIdleWander = true;
    [SerializeField] private float idleWanderRadius = 4f;
    [SerializeField] private float idleWanderSpeed = 1.5f;
    [SerializeField] private float idleWanderInterval = 2.5f;
    [SerializeField] private float idleWanderIntervalVariance = 0.5f;

    [Header("Awareness & Engagement")]
    [SerializeField] protected float awarenessRange = 25f;
    [SerializeField] protected float engagementRange = 15f;

    [Header("Line of Sight")]
    [Tooltip("Layers that block enemy vision (e.g., walls/environment).")]
    [SerializeField] private LayerMask lineOfSightObstructionMask = 0;
    [SerializeField] private float lineOfSightHeight = 1.6f;

    [Header("Attack Damage")]
    [SerializeField] protected float lightAttackDamage = 10f;
    [SerializeField] protected float heavyAttackDamage = 25f;
    [SerializeField] protected float chargeAttackDamage = 20f;

    [Header("Attack Poise Damage")]
    [SerializeField] protected int lightAttackPoiseDamage = 10;
    [SerializeField] protected int heavyAttackPoiseDamage = 25;
    [SerializeField] protected int chargeAttackPoiseDamage = 20;

    [Header("Hitbox Settings (Virtual Hitboxes)")]
    [Tooltip("Layer mask containing the Player")]
    [SerializeField] protected LayerMask playerLayerMask = ~0; // Default to all layers, but you should set this to 'Player' in inspector
    [SerializeField] protected Vector3 lightAttackHitboxOffset = new Vector3(0, 1f, 1f);
    [SerializeField] protected Vector3 lightAttackHitboxSize = new Vector3(2f, 2f, 2f);
    [SerializeField] protected Vector3 heavyAttackHitboxOffset = new Vector3(0, 1f, 1.5f);
    [SerializeField] protected Vector3 heavyAttackHitboxSize = new Vector3(2.5f, 2f, 3f);
    [SerializeField] protected Vector3 chargeAttackHitboxOffset = new Vector3(0, 1f, 1.5f);
    [SerializeField] protected Vector3 chargeAttackHitboxSize = new Vector3(3f, 2f, 3f);

    [Header("Enemy Trap")]
    [SerializeField] private bool trapEnemiesOnHit = true;
    [SerializeField] private float enemyTrapDuration = 2f;
    [SerializeField] private LayerMask enemyLayerMask = ~0;

    [Header("Timing")]
    [SerializeField] protected float stunDuration = 2f;
    [SerializeField] protected float attackCooldown = 1.5f;

    [Header("Hit Stun")]
    [SerializeField] protected float maxHitStunDuration = 5f;
    [SerializeField] protected float hitStunResetTime = 1f;
    protected float hitStunTimer;
    protected float timeSinceLastHit;
    protected bool isInHitStun;

    [Header("Hit Immunity")]
    [SerializeField] protected float hitImmunityDuration = 5f; 
    protected bool isHitImmune;
    protected float hitImmuneTimer;

    [Header("Stun Meter")]
    [SerializeField] protected float maxStunMeter = 100f;
    [SerializeField] protected float stunDecayRate = 10f;
    protected float currentStunMeter;

    [Header("Recovery")]
    [SerializeField] protected float hitRecoveryTime = 0.5f;
    protected bool isRecovering;

    [Header("References")]
    [SerializeField] protected Transform player;
    [SerializeField] protected Animator animator;

    [Header("Status Effects Things")]
    protected float _currentSpeedMultiplier = 1f;
    private float _storedNavSpeed;

    [Header("Hit Effects & Physics")]
    [Tooltip("1.0 is normal. 0.5 is light, 2.0 is heavy.")]
    public float weight = 1f; 
    public GameObject hitVfxPrefab;

    // Components
    protected NavMeshAgent navAgent;

    // State
    protected bool isAttacking;
    protected bool isCharging;
    protected bool isStunned;
    protected bool isAware;
    protected bool isEngaged;
    protected bool hasOpenedWithCharge;
    protected float attackCooldownTimer;
    private bool isBuffed;

    private Vector3 idleWanderCenter;
    private float idleWanderTimer;
    private bool isIdleWandering;

    #region Group AI & Search
    [Header("Group AI")]
    [Tooltip("How fast an enemy circles the player while it waits for its turn to attack, as a fraction of its chase speed.")]
    [SerializeField, Range(0.2f, 1f)] private float circleSpeedFraction = 0.65f;
    [Tooltip("When this enemy wakes up, every enemy within this distance wakes up with it.")]
    [SerializeField] private float alertRadius = 14f;

    [Header("Search")]
    [Tooltip("How long an enemy looks around at the spot it last saw the player before giving up.")]
    [SerializeField] private float searchLookSeconds = 3f;

    /// <summary>True for melee enemies that take part in the group's attack-token system (see CombatDirector).</summary>
    protected virtual bool UsesAttackTokens => true;

    /// <summary>False for enemies (bosses) that must never be woken by someone else's alarm.</summary>
    protected virtual bool CanBeAlerted => true;

    /// <summary>Set by the CombatDirector: only token holders may start an attack and close in.</summary>
    [System.NonSerialized] public bool HasAttackToken;

    public bool GroupAIActive => UsesAttackTokens;
    public bool IsEngagedWithPlayer => isAware && isEngaged;
    public bool IsAttackingOrCharging => isAttacking || isCharging || InPackMove;

    private Vector3 _lastSeenPlayerPos;
    private bool _hasSeenPlayer;
    private bool isSearching;
    private bool _searchDestinationSet;
    private bool _searchArrived;
    private float _searchTimer;
    private float _circleRepathTimer;
    #endregion

    // Animation parameter hashes
    protected static readonly int AnimLightAttack = Animator.StringToHash("LightAttack");
    protected static readonly int AnimHeavyAttack = Animator.StringToHash("HeavyAttack");
    protected static readonly int AnimChargeAttack = Animator.StringToHash("ChargeAttack");
    protected static readonly int AnimLightRandom = Animator.StringToHash("LightRandom");
    protected static readonly int AnimHitReaction = Animator.StringToHash("HitReaction");
    protected static readonly int AnimDie = Animator.StringToHash("Die");
    protected static readonly int AnimSpeed = Animator.StringToHash("Speed");
    protected static readonly int AnimStunned = Animator.StringToHash("Stunned");

    protected PlayerHealth playerHealth;
    protected PlayerManager playerManager;

    //death event
    public static event System.Action<BaseEnemy> OnAnyEnemyDied;

    protected virtual void Awake()
    {
        navAgent = GetComponent<NavMeshAgent>();

        // Burn / chill / jolt need one; no enemy prefab carries it, so skills were applying nothing.
        StatusManager.For(this);

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (player == null)
            player = GameObject.FindGameObjectWithTag("Player")?.transform;

        if (player != null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
            playerManager = player.GetComponent<PlayerManager>();
        }

        CombatDirector.Instance.Register(this);
        EnemyStatusIcons.Attach(this);
    }

    protected virtual void OnDestroy()
    {
        CombatDirector.Current?.Unregister(this);
    }

    protected virtual void Start()
    {
        currentHealth = maxHealth;
        navAgent.speed = chaseSpeed;
        navAgent.isStopped = true;
        navAgent.updateRotation = false;

        isAware = false;
        isEngaged = false;
        hasOpenedWithCharge = false;

        idleWanderCenter = transform.position;
        idleWanderTimer = GetNextIdleWanderDelay();

        if (animator != null)
            animator.applyRootMotion = false;
    }

    protected virtual void Update()
    {
        if (currentHealth <= 0) return;
        TickOwnFx();

        if (isAware || isEngaged)
        {
            playerManager?.SetInCombat();
        }

        if (isHitImmune)
        {
            hitImmuneTimer -= Time.deltaTime;
            if (hitImmuneTimer <= 0f) isHitImmune = false;
        }

        if (isInHitStun)
        {
            hitStunTimer += Time.deltaTime;
            timeSinceLastHit += Time.deltaTime;

            if (hitStunTimer >= maxHitStunDuration || timeSinceLastHit >= hitStunResetTime)
            {
                ExitHitStunWithImmunity();
            }
            return;
        }

        if (Evading || InPackMove) { UpdateAnimatorParameters(); return; } // stepping aside, or in a move with another: nothing else till it has

        if (attackCooldownTimer > 0)
            attackCooldownTimer -= Time.deltaTime;

        if (!isAware) CheckAwareness();
        else if (!isEngaged || !hasOpenedWithCharge) CheckEngagement();
        else ContinueCombat();

        if (!isAware && !isEngaged && !isStunned && !isAttacking && !isCharging && !isInHitStun)
        {
            UpdateIdleWander();

            if (isIdleWandering)
            {
                FaceMovementDirection();
            }
        }
        else
        {
            StopIdleWander(false);
        }

        if (isCharging) UpdateChargeAttack();

        if (isAware && !isStunned && !isAttacking && !isInHitStun && !isSearching)
        {
            FacePlayer();
        }

        UpdateSearching();
        UpdateGroupMovement();

        UpdateAnimatorParameters();
    }

    #region Group Movement
    // An enemy without an attack token doesn't rush in: it circles the player on the ring the
    // CombatDirector gives it, facing the player, until it is its turn.
    protected bool IsWaitingForToken =>
        UsesAttackTokens && isAware && isEngaged && !HasAttackToken && CombatDirector.Current != null;

    private void UpdateGroupMovement()
    {
        if (!IsWaitingForToken || isSearching) return;
        if (isAttacking || isCharging || isStunned || isInHitStun) return;

        MoveToWaitingSlot();
    }

    private void MoveToWaitingSlot()
    {
        if (!navAgent.isOnNavMesh) return;

        _circleRepathTimer -= Time.deltaTime;

        navAgent.speed = chaseSpeed * circleSpeedFraction;
        navAgent.isStopped = false;

        if (_circleRepathTimer > 0f) return;
        _circleRepathTimer = 0.2f;

        Vector3 slot = CombatDirector.Current.GetWaitingPosition(this);
        if (NavMesh.SamplePosition(slot, out NavMeshHit hit, 3f, NavMesh.AllAreas)) slot = hit.position;

        if (Vector3.SqrMagnitude(navAgent.destination - slot) > 0.25f) navAgent.SetDestination(slot);
    }

    /// <summary>Wakes this enemy because another one noticed the player (or was hit).</summary>
    public void Alert()
    {
        if (isAware || IsDead() || !CanBeAlerted) return;

        isAware = true;
        StopIdleWander(true);
        if (navAgent.isOnNavMesh) navAgent.isStopped = false;
        playerManager?.SetInCombat();
    }

    private void RaiseAlarm()
    {
        if (alertRadius > 0f) CombatDirector.Current?.AlertAround(this, alertRadius);
    }
    #endregion

    #region Search
    // Lost sight of the player: go to the last place they were seen, look around, then give up and
    // go back to idling (instead of standing in the doorway forever).
    private void OnLostSight()
    {
        if (!_hasSeenPlayer || !navAgent.isOnNavMesh)
        {
            StopChasing();
            return;
        }

        if (isSearching) return;

        isSearching = true;
        _searchDestinationSet = false;
        _searchArrived = false;
        _searchTimer = 0f;
    }

    private void UpdateSearching()
    {
        if (!isSearching) return;

        if (IsDead() || !isAware || isAttacking || isCharging || isStunned || isInHitStun || !navAgent.isOnNavMesh)
        {
            if (IsDead() || !isAware) isSearching = false;
            return;
        }

        if (!_searchDestinationSet)
        {
            _searchDestinationSet = true;
            navAgent.speed = chaseSpeed;
            navAgent.isStopped = false;
            navAgent.SetDestination(_lastSeenPlayerPos);
            return;
        }

        if (!_searchArrived)
        {
            FaceMovementDirection();

            if (!navAgent.pathPending && navAgent.remainingDistance <= navAgent.stoppingDistance + 0.8f)
            {
                _searchArrived = true;
                navAgent.isStopped = true;
                navAgent.velocity = Vector3.zero;
            }
            return;
        }

        // Look left and right at the spot, then give up.
        _searchTimer += Time.deltaTime;
        transform.Rotate(0f, Mathf.Cos(_searchTimer * 2.2f) * 70f * Time.deltaTime, 0f);

        if (_searchTimer >= searchLookSeconds) GiveUpSearch();
    }

    private void GiveUpSearch()
    {
        isSearching = false;
        isAware = false;
        isEngaged = false;
        HasAttackToken = false;
        idleWanderCenter = transform.position;
        idleWanderTimer = GetNextIdleWanderDelay();
        StopChasing();
    }
    #endregion

    public bool IsBlockingOrStunned() => isStunned || isInHitStun;

    protected void UpdateAnimatorParameters()
    {
        if (animator == null) return;
        Vector3 worldVelocity = navAgent.velocity;
        float rawSpeed = worldVelocity.magnitude;
        Vector3 localVelocityDir = transform.InverseTransformDirection(worldVelocity.normalized);
        animator.SetFloat(AnimSpeed, rawSpeed);
        animator.SetFloat("VelocityX", localVelocityDir.x);
        animator.SetFloat("VelocityZ", localVelocityDir.z);
    }

    private const float HitStunFall = 6f; // metres a second

    private void OnAnimatorMove()
    {
        if (animator == null) return;
        if (isAttacking || isInHitStun)
        {
            if (navAgent.updatePosition) navAgent.updatePosition = false;
            Vector3 to = transform.position + AdjustRootMotion(animator.deltaPosition);
            navAgent.nextPosition = to;
            // Reeling, it comes down to the floor: a blow that cuts a leap short doesn't leave it hanging where the leap had got to.
            if (isInHitStun) to.y = Mathf.MoveTowards(transform.position.y, navAgent.nextPosition.y + navAgent.baseOffset, HitStunFall * Time.deltaTime);
            transform.position = to;
        }
        else
        {
            if (!navAgent.updatePosition)
            {
                navAgent.nextPosition = transform.position;
                navAgent.updatePosition = true;
            }
        }
    }

    // Lets an attack stretch or shorten the distance its animation travels.
    protected virtual Vector3 AdjustRootMotion(Vector3 delta) => delta;

    protected virtual void ContinueCombat()
    {
        if (isAttacking || isCharging || isStunned || isInHitStun) return;
        if (!HasLineOfSightToPlayer())
        {
            OnLostSight();
            return;
        }

        float distance = GetDistanceToPlayer();
        if (distance <= attackRange)
        {
            FacePlayer();
            LightAttack();
        }
        else
        {
            ChasePlayer();
            FacePlayer();
        }
    }

    protected virtual void CheckAwareness()
    {
        if (player == null) return;
        if (GetDistanceToPlayer() <= awarenessRange && HasLineOfSightToPlayer())
        {
            isAware = true;
            StopIdleWander(true);
            navAgent.isStopped = false;
            playerManager?.SetInCombat();
            RaiseAlarm();
        }
    }

    protected virtual void CheckEngagement()
    {
        if (player == null) return;
        float distance = GetDistanceToPlayer();
        if (distance <= engagementRange && HasLineOfSightToPlayer())
        {
            isEngaged = true;
            if (!hasOpenedWithCharge)
            {
                if (CanPerformAction())
                {
                    ChargeAttack();
                    hasOpenedWithCharge = true;
                }
            }
        }
        else if (isAware && !isAttacking && !isCharging)
        {
            if (HasLineOfSightToPlayer())
            {
                ChasePlayer();
                FacePlayer();
            }
            else
            {
                OnLostSight();
            }
        }
    }

    protected float GetDistanceToPlayer() => player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;

    protected bool HasLineOfSightToPlayer()
    {
        if (player == null) return false;

        Vector3 origin = transform.position + Vector3.up * lineOfSightHeight;
        Vector3 target = player.position + Vector3.up * lineOfSightHeight;
        Vector3 direction = target - origin;
        float distance = direction.magnitude;

        bool visible = distance <= 0.01f ||
            !Physics.Raycast(origin, direction.normalized, distance, lineOfSightObstructionMask, QueryTriggerInteraction.Ignore);

        if (visible)
        {
            _lastSeenPlayerPos = player.position;
            if (!_hasSeenPlayer) MetaProgress.See(MetaProgress.Kind.Foe, GetType().Name); // the Compendium's bestiary
            _hasSeenPlayer = true;
            isSearching = false;
        }

        return visible;
    }

    private void StopChasing()
    {
        if (!navAgent.isOnNavMesh) return;
        navAgent.isStopped = true;
        navAgent.ResetPath();
        navAgent.velocity = Vector3.zero;
    }

    protected void ChasePlayer()
    {
        if (Evading || InPackMove || isAttacking || isStunned || isCharging || isInHitStun || player == null) return;
        if (!HasLineOfSightToPlayer())
        {
            OnLostSight();
            return;
        }

        // No attack token: circle the player instead of walking up to them.
        if (IsWaitingForToken)
        {
            MoveToWaitingSlot();
            return;
        }

        if (navAgent.isStopped) navAgent.isStopped = false;
        navAgent.speed = chaseSpeed;

        playerManager?.SetInCombat();

        Vector3 goal = ApproachPoint();
        if (Vector3.SqrMagnitude(navAgent.destination - goal) > 0.5f)
            navAgent.SetDestination(goal);
    }

    #region Approach
    [Header("Approach (melee enemies that take turns)")]
    [Tooltip("How many degrees off the straight line to the player it heads while it's still coming, so it arrives round a curve and not down the line. Each enemy makes a little more or less of it.")]
    [SerializeField] private float approachAngle = 35f;
    [Tooltip("This far outside its reach it stops curving and comes straight in.")]
    [SerializeField] private float approachCommit = 1.5f;
    [Tooltip("At most this many seconds ahead of a moving player it aims, to cut them off.")]
    [SerializeField] private float approachLead = 0.5f;

    private const float CurveFade = 1.5f, CurveAhead = 4f; // the curve straightens over this much before it commits; and it's steered by a point this far on
    private float _approachSide;                    // -1 / 1 while it's curving in, 0 when it isn't
    private float _approachVary;                    // its own, so no two come in alike
    private PlayerMovement _playerMove;

    // Where one coming for the player heads: ahead of them if they're moving, and round to a side until it's close.
    private Vector3 ApproachPoint()
    {
        Vector3 target = player.position;
        if (!UsesAttackTokens || !NavMesh.SamplePosition(target, out NavMeshHit under, 1.5f, NavMesh.AllAreas)) return target;
        target = under.position;

        if (_approachVary == 0f) _approachVary = Random.Range(0.6f, 1.3f);
        if (_playerMove == null) _playerMove = player.GetComponent<PlayerMovement>();

        // Ahead of them by as long as it would take the two to meet (so one running at it isn't aimed past), and no
        // further than the floor goes.
        if (_playerMove != null)
        {
            Vector3 run = _playerMove.Velocity;
            run.y = 0f;
            float apart = Vector3.Distance(target, transform.position);
            Vector3 ahead = target + run * Mathf.Min(approachLead, apart / (chaseSpeed + run.magnitude));
            target = NavMesh.Raycast(target, ahead, out NavMeshHit edge, NavMesh.AllAreas) ? edge.position : ahead;
        }

        Vector3 to = target - transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        float commit = attackRange + approachCommit * (2f - _approachVary);
        if (distance <= commit) { _approachSide = 0f; return target; }

        // Round the side it was already moving on (off the ring it waited on), else either.
        if (_approachSide == 0f)
        {
            float drift = Vector3.Dot(navAgent.velocity, Vector3.Cross(Vector3.up, to));
            _approachSide = Mathf.Abs(drift) > 0.3f * distance ? Mathf.Sign(drift) : Random.value < 0.5f ? 1f : -1f;
        }

        float angle = approachAngle * _approachVary * Mathf.Clamp01((distance - commit) / CurveFade);
        Vector3 curved = transform.position + Quaternion.AngleAxis(_approachSide * angle, Vector3.up) * to * (Mathf.Min(distance, CurveAhead) / distance);
        if (!NavMesh.Raycast(navAgent.nextPosition, curved, out _, NavMesh.AllAreas)) return curved;

        _approachSide = -_approachSide; // a wall that way: straight for now, and round the other if there's the room
        return target;
    }
    #endregion

    protected virtual float FacePlayerTurnSpeed => 10f;

    protected void FacePlayer()
    {
        if (player == null) return;
        Vector3 direction = (player.position - transform.position).normalized;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), FacePlayerTurnSpeed * Time.deltaTime);
    }

    private void FaceMovementDirection()
    {
        if (!navAgent.isOnNavMesh) return;

        Vector3 velocity = navAgent.velocity;
        velocity.y = 0f;

        if (velocity.sqrMagnitude <= 0.001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(velocity.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 10f * Time.deltaTime);
    }

    protected void FacePlayerImmediate()
    {
        if (player == null) return;
        Vector3 direction = (player.position - transform.position).normalized;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    private float GetNextIdleWanderDelay()
    {
        if (idleWanderIntervalVariance <= 0f) return idleWanderInterval;
        return idleWanderInterval + Random.Range(-idleWanderIntervalVariance, idleWanderIntervalVariance);
    }

    private void UpdateIdleWander()
    {
        if (!enableIdleWander || !navAgent.isOnNavMesh) return;

        idleWanderTimer -= Time.deltaTime;

        bool reachedDestination = isIdleWandering &&
            !navAgent.pathPending &&
            navAgent.remainingDistance <= navAgent.stoppingDistance + 0.05f;

        if (idleWanderTimer <= 0f || reachedDestination)
        {
            Vector3 target = idleWanderCenter + Random.insideUnitSphere * idleWanderRadius;
            target.y = idleWanderCenter.y;

            if (NavMesh.SamplePosition(target, out NavMeshHit hit, idleWanderRadius, NavMesh.AllAreas))
            {
                navAgent.speed = idleWanderSpeed;
                navAgent.isStopped = false;
                navAgent.SetDestination(hit.position);
                isIdleWandering = true;
            }
            else if (isIdleWandering)
            {
                navAgent.isStopped = true;
                navAgent.ResetPath();
                isIdleWandering = false;
            }

            idleWanderTimer = GetNextIdleWanderDelay();
        }
    }

    private void StopIdleWander(bool resetPath)
    {
        if (!isIdleWandering) return;

        isIdleWandering = false;
        idleWanderTimer = GetNextIdleWanderDelay();

        if (resetPath && navAgent.isOnNavMesh)
        {
            navAgent.ResetPath();
            navAgent.velocity = Vector3.zero;
        }

        if (!isCharging)
        {
            navAgent.speed = chaseSpeed;
        }
    }

    #region Combat Actions
    // Sounds a kind of enemy can swap out. A null attack sound means that enemy plays its own at a better moment.
    protected virtual string AttackEvent => "event:/Enemies/Enemy_Attack";
    protected virtual string DeathEvent => "event:/Enemies/Enemy_Death";
    // Each attack's own sound, and its own when it's hurt: an enemy with none of its own uses the shared ones.
    protected virtual string LightEvent => AttackEvent;
    protected virtual string HeavyEvent => AttackEvent;
    protected virtual string ChargeEvent => null;
    protected virtual string HurtEvent => "event:/Enemies/Enemy_Hurt";

    protected void PlaySound(string sound)
    {
        if (!string.IsNullOrEmpty(sound)) FMODUnity.RuntimeManager.PlayOneShot(sound, transform.position);
    }

    protected void PlayAttackSound()
    {
        if (AttackEvent != null) FMODUnity.RuntimeManager.PlayOneShot(AttackEvent, transform.position);
    }

    public virtual void LightAttack()
    {
        if (!CanPerformAction()) return;
        isAttacking = true;
        attackCooldownTimer = attackCooldown;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        animator?.SetFloat(AnimLightRandom, Random.Range(0, 2));
        animator?.SetTrigger(AnimLightAttack);
        PlaySound(LightEvent);
    }

    public virtual void HeavyAttack()
    {
        if (!CanPerformAction()) return;
        isAttacking = true;
        attackCooldownTimer = attackCooldown * 1.5f;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        animator?.SetTrigger(AnimHeavyAttack);
        PlaySound(HeavyEvent);
    }

    public virtual void ChargeAttack()
    {
        if (!CanPerformAction() || player == null) return;
        isCharging = true;
        attackCooldownTimer = attackCooldown * 1.8f;
        navAgent.isStopped = false;
        navAgent.updatePosition = true;
        navAgent.speed = chargeSpeed;
        navAgent.SetDestination(player.position);
        PlaySound(ChargeEvent);
    }

    protected virtual void UpdateChargeAttack()
    {
        if (player == null) { EndCharge(); return; }
        if (GetDistanceToPlayer() <= chargeStopDistance)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
            navAgent.ResetPath();
            isCharging = false;
            isAttacking = true;
            FacePlayerImmediate();
            animator?.SetTrigger(AnimChargeAttack);
        }
        else
        {
            navAgent.speed = chargeSpeed;
            navAgent.isStopped = false;
            navAgent.SetDestination(player.position);
        }
    }

    protected void EndCharge()
    {
        isCharging = false;
        navAgent.velocity = Vector3.zero;
        navAgent.speed = chaseSpeed;
    }

    protected virtual bool CanPerformAction() =>
        !Evading && !InPackMove && !PackCalled && !isAttacking && !isStunned && !isCharging && !isInHitStun && attackCooldownTimer <= 0 && MayStartAttack();

    // Melee enemies need the group's permission (an attack token) before they swing or charge.
    private bool MayStartAttack()
    {
        if (!UsesAttackTokens) return true;

        CombatDirector director = CombatDirector.Current;
        return director == null || director.MayAttack(this);
    }
    #endregion

    #region Damage, Health & Hitboxes
    /// <summary>
    /// True while a damage-over-time tick is being dealt. Ticks hurt but don't flinch the enemy, otherwise
    /// a burning enemy could never finish an attack.
    /// </summary>
    public static bool IsDotTick;

    public virtual void TakeDamage(float damage)
    {
        //Force the enemy to report its health
        Debug.Log($"<color=yellow>Enemy {gameObject.name} hit! Current Health is: {currentHealth}</color>");

        if (IsDead()) 
        {
            Debug.LogWarning("Enemy is already dead! Skipping damage and sound.");
            return;
        }

        playerManager?.SetInCombat();
        
        if (!isAware) { isAware = true; navAgent.isStopped = false; RaiseAlarm(); }
        if (!isEngaged) { isEngaged = true; hasOpenedWithCharge = true; }

        StopIdleWander(true);

        currentHealth -= damage;
        GetComponentInChildren<EnemyHealthBar>()?.ShowHealthBar();

        // Skills reach here directly (melee plays its own feedback from HitboxController). Small hits like
        // burn ticks stay silent; strong hits and kills get the full pause/flash/nudge.
        bool killed = currentHealth <= 0;
        if (!HitFeel.InMelee && (killed || damage >= 20f))
        {
            HitFeel.EnemyHit(this, killed ? HitStrength.Kill : HitStrength.Heavy);
        }

        if (killed) { Die(); return; }

        if (IsDotTick) return;

        PlaySound(HurtEvent);

        if (isHitImmune || isCharging && damage < 20f)
        {
            // Not staggered again so soon (or at all, mid-charge), but a blow still shows on it where it isn't mid-swing.
            if (isHitImmune && !isAttacking && !isCharging && !isStunned && !Evading && !InPackMove) Flinch(false, 0.5f);
            return;
        }

        isAttacking = false;
        isCharging = false;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;

        EnterHitStun();
    }

    public void SpawnHitVFX(Vector3 hitPosition, Vector3 hitDirection)
    {
        if (hitVfxPrefab != null)
        {
            Quaternion rotation = Quaternion.LookRotation(hitDirection);
            GameObject vfx = Instantiate(hitVfxPrefab, hitPosition, rotation);
            Destroy(vfx, 3f);
        }
    }

    protected virtual void Die()
    {
        StopAllCoroutines();
        if (_stunFx != null) Destroy(_stunFx);
        FoeFx.Fade(_chargeDust);
        if (OwnFx) FoeFx.Play("Foe_Death", Middle);
        isAttacking = false;
        isCharging = false;
        isRecovering = false;
        isInHitStun = false;
        isHitImmune = false;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        navAgent.enabled = false;
        ReportDeath();

        animator?.SetTrigger(AnimDie);
        gameObject.layer = LayerMask.NameToLayer("Default");
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        var healthBar = GetComponentInChildren<EnemyHealthBar>();
        if (healthBar != null) healthBar.gameObject.SetActive(false);

        var dissolve = GetComponent<DissolveExample.DissolveChilds>();
        if (dissolve != null) dissolve.StartDissolve();
        else Destroy(gameObject, 3f);

        enabled = false;
    }

    /// <summary>
    /// What every death owes the rest of the game, whatever the enemy's own death looks like: the attack token back,
    /// the death sound, the on-kill gem effects, and the player's XP. An enemy that replaces Die must call this.
    /// </summary>
    protected void ReportDeath()
    {
        CombatDirector.Current?.Unregister(this); // hands its attack token on
        FMODUnity.RuntimeManager.PlayOneShot(DeathEvent, transform.position);
        OnAnyEnemyDied?.Invoke(this); // for the gem effects manager
        if (ProgressBarCircle.Instance != null) ProgressBarCircle.Instance.AddExperience(xpValue);
    }

    /// <summary>How much harder this enemy hits than its prefab: the level's difficulty. PlayerHealth applies it.</summary>
    public float DamageScale { get; private set; } = 1f;

    /// <summary>Called by the level's EnemySpawner as it spawns the enemy, before Start fills its health.</summary>
    public void ScaleForLevel(float healthMultiplier, float damageMultiplier)
    {
        maxHealth *= healthMultiplier;
        currentHealth = maxHealth;
        DamageScale = damageMultiplier;
    }

    public bool IsDead() => currentHealth <= 0;

    // ============== UPDATED HITBOX LOGIC ==============
    public void OnLightAttackHit()
    {
        OnMeleeHitFx(false);
        SwingFx(false);
        if (LimbStrike(lightAttackDamage, lightAttackPoiseDamage, true)) return; // its fist itself
        if (playerHealth == null && player != null) playerHealth = player.GetComponentInParent<PlayerHealth>();
        float before = playerHealth != null ? playerHealth.CurrentHealth : 0f;
        if (TryDamagePlayerHitbox(lightAttackDamage, lightAttackPoiseDamage, lightAttackHitboxOffset, lightAttackHitboxSize)
            && playerHealth != null && playerHealth.CurrentHealth < before)
            OnLightAttackLanded(); // it hurt: not rolled through, parried or shielded
    }

    /// <summary>A light attack actually hurt the player. Enemies override this for what the hit does besides damage.</summary>
    protected virtual void OnLightAttackLanded() { }
    public void OnHeavyAttackHit() { OnMeleeHitFx(true); SwingFx(true); DealHeavyHit(); }

    /// <summary>The swing animation reached its hit frame. Enemies override this to play their own effect.</summary>
    protected virtual void OnMeleeHitFx(bool heavy) { }

    /// <summary>Damages whatever is in the heavy hitbox. Enemies whose reach changes per attack override this.</summary>
    protected virtual void DealHeavyHit()
    {
        if (!LimbStrike(heavyAttackDamage, heavyAttackPoiseDamage)) HeavyBox();
    }
    private void HeavyBox() => TryDamagePlayerHitbox(heavyAttackDamage, heavyAttackPoiseDamage, heavyAttackHitboxOffset, heavyAttackHitboxSize);
    public void OnChargeAttackHit() { SwingFx(true); if (!LimbStrike(chargeAttackDamage, chargeAttackPoiseDamage)) ChargeHit(); }
    private void ChargeHit() => TryDamagePlayerHitbox(chargeAttackDamage, chargeAttackPoiseDamage, chargeAttackHitboxOffset, chargeAttackHitboxSize);

    protected bool TryDamagePlayerHitbox(float damage, int poiseDamage, Vector3 localOffset, Vector3 boxSize)
    {
        Vector3 center = transform.TransformPoint(localOffset);
        int combinedMask = playerLayerMask | enemyLayerMask;
        Collider[] hits = Physics.OverlapBox(center, boxSize / 2f, transform.rotation, combinedMask);

        bool hitPlayer = false;
        HashSet<BaseEnemy> trappedEnemies = new HashSet<BaseEnemy>();

        foreach (Collider hit in hits)
        {
            if (hit.CompareTag("Player"))
            {
                if (playerHealth == null)
                {
                    playerHealth = hit.GetComponentInParent<PlayerHealth>();
                }

                if (playerHealth != null)
                {
                    playerHealth.TakeDamage(damage, poiseDamage, gameObject);
                    playerManager?.SetInCombat();
                    hitPlayer = true;
                }

                continue;
            }

            if (!trapEnemiesOnHit || enemyTrapDuration <= 0f) continue;

            BaseEnemy enemy = hit.GetComponentInParent<BaseEnemy>();
            if (enemy == null || enemy == this || enemy.IsDead()) continue;

            if (trappedEnemies.Add(enemy))
            {
                enemy.ApplyStun(enemyTrapDuration);
            }
        }

        return hitPlayer;
    }

    public virtual void OnAttackEnd()
    {
        isAttacking = false;
        isCharging = false;
        CombatDirector.Current?.NotifyAttackEnded(this);
        navAgent.updatePosition = true;
        navAgent.nextPosition = transform.position;
        FacePlayerImmediate();

        if (!isStunned && !isInHitStun && navAgent.isOnNavMesh)
        {
            navAgent.speed = chaseSpeed;
            navAgent.isStopped = false;
        }
    }

    public void ApplyPermanentBuff(float damageMultiplier, float attackSpeedMultiplier, GameObject buffVfxPrefab)
    {
        if (isBuffed)
        {
            Debug.Log($"{gameObject.name}: Buff ignored (already buffed).");
            return;
        }

        isBuffed = true;
        Debug.Log($"{gameObject.name}: Buff applied (damageMultiplier={damageMultiplier}, attackSpeedMultiplier={attackSpeedMultiplier}).");

        if (damageMultiplier > 0f)
        {
            lightAttackDamage *= damageMultiplier;
            heavyAttackDamage *= damageMultiplier;
            chargeAttackDamage *= damageMultiplier;
        }

        if (attackSpeedMultiplier > 0f)
        {
            attackCooldown = Mathf.Max(0.05f, attackCooldown / attackSpeedMultiplier);
        }

        if (buffVfxPrefab != null)
        {
            GameObject vfxInstance = Instantiate(buffVfxPrefab, transform);
            vfxInstance.transform.localPosition = Vector3.zero;
            vfxInstance.transform.localRotation = Quaternion.identity;
            Debug.Log($"{gameObject.name}: Buff VFX spawned ({buffVfxPrefab.name}).");
        }
        else
        {
            Debug.LogWarning($"{gameObject.name}: Buff VFX prefab is null.");
        }
    }

    public bool IsBuffed()
    {
        return isBuffed;
    }
    #endregion

    #region Limb hitboxes
    [Header("Limb hitboxes")]
    [Tooltip("For an enemy built like a man: its punches and kicks hit with the fist or foot itself, wherever the swing " +
             "takes it, and not with a box in front of it. Off, they use the boxes above.")]
    [SerializeField] protected bool limbHitboxes = false;
    [Tooltip("How long the limb is live from the swing's hit moment, and how big it is (metres).")]
    [SerializeField] protected float limbStrikeSeconds = 0.18f;
    [SerializeField] protected float limbRadius = 0.5f;

    private Transform[] _limbs; // its hands and feet
    private Coroutine _limbStrike;

    /// <summary>The blow lands with whichever hand or foot is out in front, for a moment from now. False if this enemy
    /// has no such limbs (the caller uses its box).</summary>
    protected bool LimbStrike(float damage, int poiseDamage, bool light = false)
    {
        if (!limbHitboxes || animator == null || !animator.isHuman || limbStrikeSeconds <= 0f) return false;
        if (_limbs == null)
        {
            var found = new List<Transform>();
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                if (animator.GetBoneTransform(bone) is Transform limb && limb != null) found.Add(limb);
            _limbs = found.ToArray();
        }
        if (_limbs.Length == 0) return false;

        // The one furthest out the way it's facing is the one it's hitting with.
        Transform striking = _limbs[0];
        foreach (Transform limb in _limbs)
            if (Vector3.Dot(limb.position - transform.position, transform.forward) > Vector3.Dot(striking.position - transform.position, transform.forward)) striking = limb;

        if (_limbStrike != null) StopCoroutine(_limbStrike);
        _limbStrike = StartCoroutine(LimbRoutine(striking, damage, poiseDamage, light));
        return true;
    }

    private IEnumerator LimbRoutine(Transform limb, float damage, int poiseDamage, bool light)
    {
        Vector3 last = limb.position;
        for (float t = 0f; t < limbStrikeSeconds && !IsDead() && !isStunned && !isInHitStun; t += Time.deltaTime)
        {
            // Swept from where it was a frame ago, so a fast swing can't pass through him between two frames.
            foreach (Collider hit in Physics.OverlapCapsule(last, limb.position, limbRadius, playerLayerMask))
            {
                if (!hit.CompareTag("Player")) continue;
                if (playerHealth == null) playerHealth = hit.GetComponentInParent<PlayerHealth>();
                if (playerHealth == null) continue;
                float before = playerHealth.CurrentHealth;
                playerHealth.TakeDamage(damage, poiseDamage, gameObject);
                playerManager?.SetInCombat();
                if (light && playerHealth.CurrentHealth < before) OnLightAttackLanded();
                _limbStrike = null;
                yield break; // once a swing
            }
            // (As its box did: another enemy the limb catches is knocked out of the fight for a moment.)
            if (trapEnemiesOnHit && enemyTrapDuration > 0f)
                foreach (Collider hit in Physics.OverlapCapsule(last, limb.position, limbRadius, enemyLayerMask))
                {
                    BaseEnemy other = hit.GetComponentInParent<BaseEnemy>();
                    if (other != null && other != this && !other.IsDead()) other.ApplyStun(enemyTrapDuration);
                }
            last = limb.position;
            yield return null;
        }
        _limbStrike = null;
    }
    #endregion

    #region Own effects (FoeFx)
    /// <summary>False for an enemy with effects all of its own (a boss): none of these play for it.</summary>
    protected virtual bool OwnFx => true;
    private GameObject _stunFx;
    private bool _wasWindingUp;
    private GameObject _chargeDust;

    // Where its effects go: its middle, and the top of its head.
    protected Vector3 Middle => TryGetComponent(out Collider body) ? body.bounds.center : transform.position + Vector3.up;
    protected Vector3 Crown => TryGetComponent(out Collider body) ? new Vector3(body.bounds.center.x, body.bounds.max.y, body.bounds.center.z) : transform.position + Vector3.up * 2f;

    // A glint as any attack of a pack fighter's begins (the tell), and dust behind it for as long as it charges.
    private void TickOwnFx()
    {
        if (!OwnFx) return;
        bool windingUp = isAttacking || isCharging;
        if (windingUp && !_wasWindingUp && UsesAttackTokens) FoeFx.Play("Foe_Tell", Vector3.Lerp(Middle, Crown, 0.6f) + transform.forward * 0.4f, transform);
        _wasWindingUp = windingUp;

        if (isCharging && _chargeDust == null) _chargeDust = FoeFx.Play("Foe_Charge", transform.position, transform.rotation, transform);
        else if (!isCharging && _chargeDust != null) { FoeFx.Fade(_chargeDust); _chargeDust = null; }
    }

    /// <summary>The sweep of a blow in front of it, as it lands.</summary>
    protected void SwingFx(bool heavy, float reach = 1.3f)
    {
        if (OwnFx)
            FoeFx.Play("Foe_Swing", Middle + transform.forward * reach, transform.rotation, null, heavy ? 1.5f : 1f);
    }
    #endregion

    #region Evading
    [Header("Reactions")]
    [Tooltip("How often it steps off the line of a blow it sees coming (a heavy being charged at it). Only for enemies " +
             "whose animator has the Evade_L / Evade_R states.")]
    [SerializeField, Range(0f, 1f)] protected float evadeChance = 0.3f;
    [SerializeField] protected float evadeDistance = 2.6f;
    [SerializeField] protected float evadeSeconds = 0.3f;
    [Tooltip("Seconds before it may try again, whether or not it stepped.")]
    [SerializeField] protected float evadeCooldown = 5f;

    private static readonly int AnimEvadeLeft = Animator.StringToHash("Evade_L"), AnimEvadeRight = Animator.StringToHash("Evade_R");
    private float _nextEvade;
    /// <summary>Stepping out of the way: it does nothing else until it's done.</summary>
    public bool Evading { get; private set; }

    /// <summary>
    /// A blow's coming from there, along that way (the CombatDirector tells it): it may step to the side of it and a
    /// little back. True if it did.
    /// </summary>
    public bool TryEvade(Vector3 from, Vector3 along)
    {
        if (IsDead() || !isAware || Evading || InPackMove || isStunned || isInHitStun || isAttacking || isCharging) return false;
        if (animator == null || !animator.HasState(0, AnimEvadeLeft) || !navAgent.isOnNavMesh || Time.time < _nextEvade) return false;
        _nextEvade = Time.time + evadeCooldown * Random.Range(0.8f, 1.3f);
        if (Random.value > evadeChance) return false;

        // To whichever side of the blow it already stands on, and back from where it comes.
        Vector3 off = Vector3.ProjectOnPlane(transform.position - from, Vector3.up);
        Vector3 side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(along, Vector3.up)).normalized;
        if (Vector3.Dot(side, off) < 0f) side = -side;
        Vector3 step = (side * 0.8f + off.normalized * 0.6f).normalized * evadeDistance;
        if (NavMesh.Raycast(transform.position, transform.position + step, out NavMeshHit edge, NavMesh.AllAreas))
            step = edge.position - transform.position; // as far as the floor goes
        if (step.magnitude < 0.8f) return false;       // cornered: it stands

        animator.CrossFadeInFixedTime(Vector3.Dot(step, transform.right) >= 0f ? AnimEvadeRight : AnimEvadeLeft, 0.05f, 0, 0f);
        FoeFx.Play("Foe_Evade", transform.position, Quaternion.LookRotation(step.normalized));
        StartCoroutine(Evade(step));
        return true;
    }

    private IEnumerator Evade(Vector3 by)
    {
        Evading = true;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;
        for (float t = 0f; t < evadeSeconds && !IsDead() && !isStunned && !isInHitStun; t += Time.deltaTime)
        {
            if (navAgent.isOnNavMesh) navAgent.Move(by * (Time.deltaTime / evadeSeconds));
            FacePlayer();
            yield return null;
        }
        Evading = false;
        if (!IsDead() && !isStunned && navAgent.isOnNavMesh) navAgent.isStopped = false;
    }
    #endregion

    #region Stun
    public virtual void ApplyStun(float duration)
    {
        // Not isHitImmune: that's only the hit-reaction's cooldown, and every stun lands right after a hit.
        if (isStunned || isCharging) return;
        StartCoroutine(StunRoutine(duration));
    }

    /// <summary>Caught and held (a Tether's chain): a stun that stops a charge too.</summary>
    public void Seize(float duration)
    {
        isCharging = false;
        ApplyStun(duration);
    }

    private IEnumerator StunRoutine(float duration)
    {
        isStunned = true;
        isAttacking = false;
        isCharging = false;
        isInHitStun = false;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;

        // Stars round its head for as long as it's out.
        if (OwnFx) { _stunFx = FoeFx.Play("Foe_Stun", Crown + Vector3.up * 0.25f, transform); if (_stunFx != null) Destroy(_stunFx, duration); }

        yield return new WaitForSeconds(duration);

        isStunned = false;
        if (navAgent.isOnNavMesh) navAgent.isStopped = false;
    }

    protected virtual void EnterHitStun()
    {
        bool fresh = !isInHitStun;
        if (fresh)
        {
            isInHitStun = true;
            hitStunTimer = 0f;
            isHitImmune = true;
            hitImmuneTimer = hitImmunityDuration;
        }
        timeSinceLastHit = 0f;
        Flinch(fresh);
    }

    #region Flinching
    [Header("Being hit")]
    [Tooltip("How far a hit that makes it flinch shoves it, for a weight of 1: a light one, and a heavy. 0 for an enemy that's never moved (a boss).")]
    [SerializeField] protected Vector2 hitKnockback = new Vector2(0.3f, 0.9f);

    private static readonly int AnimFlinchFront = Animator.StringToHash("Flinch_Front"), AnimFlinchBack = Animator.StringToHash("Flinch_Back"),
        AnimFlinchLeft = Animator.StringToHash("Flinch_Left"), AnimFlinchRight = Animator.StringToHash("Flinch_Right"),
        AnimFlinchHeavy = Animator.StringToHash("Flinch_Heavy"), AnimFlinchHead = Animator.StringToHash("Flinch_Head");

    private Vector3 _struckAlong;
    private bool _struckHeavy;
    private float _struckAt = -10f;

    private HurtZone _struckZone;

    /// <summary>The blow about to land (TakeDamage, next): which way it's travelling, whether it's a heavy one, and where
    /// on it it lands. Whoever deals the damage says; with nothing said, it's taken as coming straight from the player,
    /// to the body.</summary>
    public void StruckFrom(Vector3 along, bool heavy, HurtZone zone = HurtZone.Body)
    {
        _struckAlong = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        _struckHeavy = heavy;
        _struckZone = zone;
        _struckAt = Time.time;
    }

    // Reels the way the blow went: off the struck shoulder for one from a side, back for one from the front, forward for
    // one from behind, and thrown back by a heavy. Enemies without those clips flinch the one way they have, once.
    private void Flinch(bool fresh, float shoveScale = 1f)
    {
        Vector3 along = Time.time - _struckAt < 0.1f ? _struckAlong : Vector3.zero;
        bool heavy = Time.time - _struckAt < 0.1f && _struckHeavy;
        if (along == Vector3.zero && player != null) along = Vector3.ProjectOnPlane(transform.position - player.position, Vector3.up).normalized;

        if (animator != null && animator.HasState(0, AnimFlinchFront))
        {
            float forward = Vector3.Dot(along, transform.forward), right = Vector3.Dot(along, transform.right);
            bool head = Time.time - _struckAt < 0.1f && _struckZone == HurtZone.Head && animator.HasState(0, AnimFlinchHead);
            int state = forward > 0.3f ? AnimFlinchBack                    // going its own way: from behind
                : head ? AnimFlinchHead                                    // caught on the head: it snaps back
                : heavy ? AnimFlinchHeavy
                : right > 0.35f ? AnimFlinchLeft                           // going to its right: it caught its left side
                : right < -0.35f ? AnimFlinchRight
                : AnimFlinchFront;
            animator.CrossFadeInFixedTime(state, 0.04f, 0, 0f);
        }
        else if (fresh) animator?.SetTrigger(AnimHitReaction);

        float shove = (heavy ? hitKnockback.y : hitKnockback.x) * shoveScale / Mathf.Max(0.5f, weight);
        if (shove > 0f) Knock(along * shove, 0.12f);
    }

    /// <summary>Moved that far over that long, along the floor, whatever it's doing (a hit's shove, a wave's push).</summary>
    public void Knock(Vector3 by, float seconds)
    {
        if (IsDead() || !gameObject.activeInHierarchy || by == Vector3.zero) return;
        StartCoroutine(KnockRoutine(by, seconds));
    }

    // Through nextPosition, which stops at the navmesh's edge: while it's flinching it moves by root motion, the agent's
    // own position updates off, and Move() would do nothing.
    private IEnumerator KnockRoutine(Vector3 by, float seconds)
    {
        for (float t = 0f; t < seconds && !IsDead(); t += Time.deltaTime)
        {
            if (navAgent == null || !navAgent.isOnNavMesh) yield break;
            navAgent.nextPosition = transform.position + by * (Time.deltaTime / seconds);
            transform.position = navAgent.nextPosition;
            yield return null;
        }
    }
    #endregion

    protected virtual void ExitHitStunWithImmunity()
    {
        isInHitStun = false;
        hitStunTimer = 0f;
        timeSinceLastHit = 0f;
        navAgent.updatePosition = true;
        navAgent.nextPosition = transform.position;
        if (!isStunned && navAgent.isOnNavMesh) navAgent.isStopped = false;
    }
    #endregion

    // This lets you see the attack hitboxes in the Unity Editor when selecting the enemy
    private void OnDrawGizmosSelected()
    {
        DrawBoxGizmo("Light Attack Hitbox", lightAttackHitboxOffset, lightAttackHitboxSize, new Color(1, 0, 0, 0.3f));
        DrawBoxGizmo("Heavy Attack Hitbox", heavyAttackHitboxOffset, heavyAttackHitboxSize, new Color(1, 0.5f, 0, 0.3f));
        DrawBoxGizmo("Charge Attack Hitbox", chargeAttackHitboxOffset, chargeAttackHitboxSize, new Color(0.5f, 0, 1, 0.3f));
    }

    private void DrawBoxGizmo(string label, Vector3 offset, Vector3 size, Color color)
    {
        Gizmos.color = color;
        Matrix4x4 rotationMatrix = Matrix4x4.TRS(transform.position, transform.rotation, transform.lossyScale);
        Gizmos.matrix = rotationMatrix;
        Gizmos.DrawCube(offset, size);
        Gizmos.DrawWireCube(offset, size);
    }

    /// <summary>
    /// The share of its health at which this enemy enters its second phase; 0 if it has none, or is in it already.
    /// </summary>
    public virtual float PhaseTwoAt => 0f;

    /// <summary>Debug menu: takes it down to its second phase the normal way, through TakeDamage.</summary>
    public bool DebugForcePhaseTwo()
    {
        if (PhaseTwoAt <= 0f || IsDead()) return false;

        TakeDamage(Mathf.Max(1f, currentHealth - maxHealth * PhaseTwoAt + 1f));
        return true;
    }

    public float GetHealthPercentage()
    {
        if (maxHealth <= 0f)
            return 0f;
        return Mathf.Clamp01(currentHealth / maxHealth);
    }

    /// <summary>Given back that share of its full health (a priest's beam). Never past full, and nothing for the dead.</summary>
    public void Mend(float share)
    {
        if (!IsDead()) currentHealth = Mathf.Min(maxHealth, currentHealth + maxHealth * share);
    }

    /// <summary>Nothing of the level between those two points.</summary>
    protected bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 along = to - from;
        return along.sqrMagnitude < 0.0001f || !Physics.Raycast(from, along.normalized, along.magnitude, lineOfSightObstructionMask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>How far from there, that way, before the level is in the way: at most that far.</summary>
    protected float Reach(Vector3 from, Vector3 along, float most) =>
        Physics.Raycast(from, along, out RaycastHit wall, most, lineOfSightObstructionMask, QueryTriggerInteraction.Ignore) ? wall.distance : most;

    /// <summary>Nothing of the level between its eyes and there.</summary>
    protected bool SeesPoint(Vector3 point)
    {
        Vector3 origin = transform.position + Vector3.up * lineOfSightHeight, to = point - origin;
        return to.sqrMagnitude < 0.0001f || !Physics.Raycast(origin, to.normalized, to.magnitude, lineOfSightObstructionMask, QueryTriggerInteraction.Ignore);
    }

    public bool IsAttacking()
    {
        return isAttacking;
    }

    #region StatusEffects
    public void SetSpeedMultiplier(float newMultiplier)
    {
        _currentSpeedMultiplier = newMultiplier;
        if (navAgent.isOnNavMesh && !isCharging) 
            navAgent.speed = chaseSpeed * _currentSpeedMultiplier;
            
        if (animator != null) 
            animator.speed = _currentSpeedMultiplier;
    }

    public void ResetSpeedMultiplier()
    {
        SetSpeedMultiplier(1f);
    }

    // Freezes can overlap (a hit pause during a jolt stun, two quick hits). Counting them means the
    // enemy only resumes when the last one ends, and the speed saved is always the real one, not 0.
    private int _hitstopHolds;

    public void FreezeForHitstop()
    {
        if (_hitstopHolds++ > 0) return;

        // 1. Freeze the animation mid-frame
        if (animator != null) animator.speed = 0f;

        // 2. Safely halt the pathfinding without breaking their AI state
        if (navAgent.isOnNavMesh)
        {
            _storedNavSpeed = navAgent.speed;
            navAgent.speed = 0f;
            navAgent.velocity = Vector3.zero; // Stops any sliding!
        }
    }

    public void UnfreezeFromHitstop()
    {
        if (_hitstopHolds == 0 || --_hitstopHolds > 0) return;

        // 1. Unpause the animation (at the current slow/speed status, not blindly 1)
        if (animator != null) animator.speed = _currentSpeedMultiplier;

        // 2. Give them their speed back so they continue exactly what they were doing
        if (navAgent.isOnNavMesh)
        {
            navAgent.speed = _storedNavSpeed;
        }
    }

    #endregion

}
