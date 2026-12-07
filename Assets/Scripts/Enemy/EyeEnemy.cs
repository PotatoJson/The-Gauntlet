using DG.Tweening;
using UnityEngine;
using UnityEngine.AI;

public class EyeEnemy : BaseEnemy
{
    // Ranged enemies keep their own spacing; they don't queue for the melee attack tokens.
    protected override bool UsesAttackTokens => false;
    protected override string HurtEvent => "event:/Foes/Eye_Hurt";


    [Header("Eye Enemy Settings")]
    [SerializeField] private float preferredDistance = 10f;
    [Tooltip("Nearer than this, it backs off to its preferred distance before shooting again.")]
    [SerializeField] private float retreatDistance = 5f;
    [SerializeField] private float fireballCooldown = 5f;
    [SerializeField] private float rangedAttackDuration = 0.6f;
    [Tooltip("How long the fireball visibly builds up before it is shot. Hitting the eye in this time cancels the shot.")]
    [SerializeField] private float fireballChargeSeconds = 0.9f;
    [Tooltip("Where the fireball builds up, from the spawn point: in front of the pupil, so the body doesn't hide it.")]
    [SerializeField] private Vector3 fireballChargeOffset = new Vector3(0f, 0.85f, 1.2f);
    [SerializeField] private float recoilDistance = 2f;
    [SerializeField] private float recoilDuration = 0.15f;

    [Header("Projectile")]
    [SerializeField] private GameObject fireballPrefab;
    [Tooltip("Black hole that swallows the eyeball when it dies.")]
    [SerializeField] private BlackHoleFx deathBlackHolePrefab;
    [SerializeField] private Transform fireballSpawnPoint;

    private float fireballTimer = 0f;
    private bool _retreating;
    private float aiDecisionTimer;
    private float aiDecisionInterval = 0.4f;
    private Coroutine recoilRoutine;
    private bool hasFiredThisAttack;
    private Coroutine deathRoutine;
    private EyeChargeFx chargeFx;
    private float scriptedShotDamage; // set by FireNow, for that one shot

    private Vector3 FireballChargePoint => fireballSpawnPoint.position + transform.TransformDirection(fireballChargeOffset);

    // Animation hash for shooting (matching base class light attack if applicable, or custom)
    protected static readonly int AnimShoot = Animator.StringToHash("LightAttack");

    protected override void Start()
    {
        base.Start();
        // Immediately tell the base class we've "opened" so it never forces a charge attack on us
        hasOpenedWithCharge = true;
    }

    protected override void Update()
    {
        base.Update();

        if (IsDead() || isStunned || isInHitStun) return;

        // Don't do anything until aware and engaged
        if (!isAware || !isEngaged) return;

        // Tick down our custom 5-second cooldown timer
        if (fireballTimer > 0f)
        {
            fireballTimer -= Time.deltaTime;
        }

        if (isAttacking) return;

        aiDecisionTimer -= Time.deltaTime;
        if (aiDecisionTimer <= 0f)
        {
            aiDecisionTimer = aiDecisionInterval + Random.Range(-0.1f, 0.1f);
            MakeDecision();
        }
    }

    /// <summary>
    /// Override to prevent BaseEnemy from forcing standard melee engagement.
    /// </summary>
    protected override void ContinueCombat()
    {
        // Leaving this blank stops the base combat loop (which forces Light/Heavy attacks).
        // It's handled entirely by MakeDecision() for this ranged enemy.
    }

    /// <summary>
    /// Override the engagement check so we never attempt an opener charge attack
    /// </summary>
    protected override void CheckEngagement()
    {
        if (player == null) return;

        float distance = GetDistanceToPlayer();

        if (distance <= engagementRange)
        {
            isEngaged = true;
            hasOpenedWithCharge = true; // skip opener charge entirely
        }
        else if (isAware && !isAttacking && !isCharging)
        {
            ChasePlayer();
            FacePlayer();
        }
    }

    private void MakeDecision()
    {
        if (isAttacking || isStunned) return;

        float distance = GetDistanceToPlayer();

        if (distance > preferredDistance)
        {
            ChasePlayer();
            FacePlayer();
        }
        else if ((distance < retreatDistance || (_retreating && distance < preferredDistance - 1f)) && Retreat(distance))
        {
            _retreating = true; // all the way back to where it likes to shoot from, not just out of reach; it can't shoot while it does
            FacePlayer();
        }
        else
        {
            _retreating = false;
            // Within preferred range
            if (navAgent != null)
            {
                navAgent.isStopped = true;
                navAgent.velocity = Vector3.zero;
            }
            FacePlayerImmediate();

            if (fireballTimer <= 0f)
            {
                ShootFireball();
            }
        }
    }

    // Crowded: away from the player, as far as it likes to stand, if there's floor that way. False if it's cornered
    // (then it stands and shoots).
    private bool Retreat(float distance)
    {
        if (navAgent == null || !navAgent.isOnNavMesh || player == null) return false;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - player.position, Vector3.up).normalized;
        Vector3 to = transform.position + away * (preferredDistance - distance);
        if (NavMesh.Raycast(transform.position, to, out NavMeshHit edge, NavMesh.AllAreas)) to = edge.position;
        if (Vector3.Distance(to, transform.position) < 1.5f) return false;
        navAgent.isStopped = false;
        navAgent.speed = chaseSpeed;
        navAgent.SetDestination(to);
        return true;
    }

    private void MaintainDistance()
    {
        float distance = GetDistanceToPlayer();
        if (distance > preferredDistance)
        {
            ChasePlayer();
        }
        else if (navAgent != null)
        {
            navAgent.isStopped = true;
        }
        FacePlayer();
    }

    private void ShootFireball()
    {
        if (!CanPerformAction()) return;

        isAttacking = true;
        hasFiredThisAttack = false;
        fireballTimer = fireballCooldown;
        if (navAgent != null) navAgent.isStopped = true;

        StartCoroutine(ChargeThenShoot());
    }

    /// <summary>
    /// Charges and fires one shot at the player right now, whatever it was doing, for this much damage. For scripted
    /// moments, like the tutorial's ambush.
    /// </summary>
    public void FireNow(float damage)
    {
        scriptedShotDamage = damage;
        isAttacking = true;
        hasFiredThisAttack = false;
        fireballTimer = fireballCooldown;
        if (navAgent != null && navAgent.isOnNavMesh) navAgent.isStopped = true;

        StartCoroutine(ChargeThenShoot());
    }

    private System.Collections.IEnumerator ChargeThenShoot()
    {
        if (fireballSpawnPoint != null)
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/Enemies/Caster_Cast", fireballSpawnPoint.position);
            chargeFx = EnemyFx.FireballCharge(FireballChargePoint, fireballChargeSeconds);
        }

        for (float elapsed = 0f; elapsed < fireballChargeSeconds; elapsed += Time.deltaTime)
        {
            // TakeDamage clears isAttacking, so a hit in the wind-up costs the Eyeball this shot.
            if (!isAttacking || isStunned || isInHitStun)
            {
                CancelCharge();
                if (isAttacking) OnAttackEnd();
                yield break;
            }

            FacePlayer();
            if (chargeFx != null) chargeFx.transform.position = FireballChargePoint;
            yield return null;
        }

        CancelInvoke(nameof(OnRangedAttackEnd));
        Invoke(nameof(OnRangedAttackEnd), Mathf.Max(0.05f, rangedAttackDuration));

        if (animator != null)
        {
            // Trigger animation. You can hook an Animation Event to 'SpawnFireballProjectile' to fire it mid-animation.
            animator.SetTrigger(AnimShoot);
        }
        else
        {
            // Fallback if there is no animator setup
            SpawnFireballProjectile();
        }
    }

    private void CancelCharge()
    {
        if (chargeFx != null) chargeFx.Cancel();
        chargeFx = null;
        scriptedShotDamage = 0f;
    }

    /// <summary>
    /// Call this via an Animation Event roughly when the eye actually releases the fireball 
    /// so it syncs up properly with the visual animation.
    /// </summary>
    public void SpawnFireballProjectile()
    {
        if (hasFiredThisAttack) return;
        hasFiredThisAttack = true;
        FoeFx.Play("Foe_Muzzle", FireballChargePoint, transform.rotation);
        float shotDamage = scriptedShotDamage;
        scriptedShotDamage = 0f;

        if (fireballPrefab != null && fireballSpawnPoint != null)
        {
            if (chargeFx != null) chargeFx.Release();
            chargeFx = null;

            // Calculate direction to player aiming slightly upwards or at center mass
            Vector3 firePoint = FireballChargePoint;
            Vector3 directionToPlayer = (player.position + Vector3.up * 1.5f) - firePoint;
            if (directionToPlayer.sqrMagnitude < 0.0001f)
            {
                directionToPlayer = transform.forward;
            }

            Quaternion rotationToPlayer = Quaternion.LookRotation(directionToPlayer);

            FMODUnity.RuntimeManager.PlayOneShot("event:/Foes/Eye_Shot", firePoint);
            GameObject fireballObject = Instantiate(fireballPrefab, firePoint, rotationToPlayer);

            EnemyProjectile projectile = fireballObject.GetComponent<EnemyProjectile>();
            if (projectile != null)
            {
                projectile.Initialize(gameObject);
                projectile.SetDirection(directionToPlayer);
                projectile.stopOnEnvironment = true; // bursts on walls instead of flying through them
                if (shotDamage > 0f) projectile.Damage = shotDamage;
            }

            ApplyRecoil();
        }
        else
        {
            Debug.LogWarning($"{gameObject.name}: Fireball Prefab or Spawn Point is missing!");
        }
    }

    private void ApplyRecoil()
    {
        if (recoilDistance <= 0f || recoilDuration <= 0f) return;

        Vector3 recoilOffset = -transform.forward * recoilDistance;

        if (recoilRoutine != null)
        {
            StopCoroutine(recoilRoutine);
        }

        recoilRoutine = StartCoroutine(ApplyRecoilRoutine(recoilOffset));
    }

    private System.Collections.IEnumerator ApplyRecoilRoutine(Vector3 recoilOffset)
    {
        Vector3 startPosition = transform.position;
        Vector3 targetPosition = startPosition + recoilOffset;
        float elapsed = 0f;

        while (elapsed < recoilDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / recoilDuration);
            float easedT = t * t * (3f - 2f * t);
            Vector3 newPosition = Vector3.Lerp(startPosition, targetPosition, easedT);

            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.Move(newPosition - transform.position);
                navAgent.nextPosition = transform.position;
            }
            else
            {
                transform.position = newPosition;
            }

            yield return null;
        }

        recoilRoutine = null;
    }

    protected override void Die()
    {
        if (deathRoutine != null) return;

        StopAllCoroutines();
        CancelCharge();
        isAttacking = false;
        isCharging = false;
        isRecovering = false;
        isInHitStun = false;
        isHitImmune = false;

        if (navAgent != null)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
            navAgent.enabled = false;
        }
        ReportDeath(); // XP, death sound, on-kill gems: this Die doesn't go through the base one

        animator?.SetTrigger(AnimDie);
        SpawnDeathBlackHole();
        gameObject.layer = LayerMask.NameToLayer("Default");

        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        var healthBar = GetComponentInChildren<EnemyHealthBar>();
        if (healthBar != null) healthBar.gameObject.SetActive(false);

        if (animator == null)
        {
            Destroy(gameObject, 3f);
        }
    }

    // The eyeball is swallowed by a small black hole where it floated: it shrinks into it while the hole opens,
    // spins and collapses.
    private void SpawnDeathBlackHole()
    {
        if (deathBlackHolePrefab == null) return;

        Vector3 centre = transform.position + Vector3.up;
        Renderer body = GetComponentInChildren<Renderer>();
        if (body != null) centre = body.bounds.center;

        BlackHoleFx hole = Instantiate(deathBlackHolePrefab, centre, Quaternion.identity);
        hole.Play();

        transform.DOScale(Vector3.zero, 1.0f).SetEase(Ease.InCubic).SetLink(gameObject);
    }

    public void OnDieAnimationEnd()
    {
        Destroy(gameObject);
    }

    /// <summary>
    /// Call this via an Animation Event at the very end of the shoot animation.
    /// </summary>
    public void OnRangedAttackEnd()
    {
        CancelCharge(); // only still here if a hit cut the shoot animation before it released the fireball
        OnAttackEnd();
    }
}