using System.Collections;
using UnityEngine;

public class ShieldEnemy : BaseEnemy
{
    protected override string HurtEvent => "event:/Foes/Shield_Hurt";

    [Header("Shield Settings")]
    [SerializeField] private float shieldBashDamage = 20f;
    [SerializeField] private float shieldBashInterval = 5f;
    [SerializeField] private float shieldBashIntervalVariance = 1f;
    [SerializeField] private float shieldRecoveryDuration = 3f;

    [Header("Shield Bash Hitbox")]
    [SerializeField] private Vector3 shieldBashHitboxOffset = new Vector3(0f, 1f, 1.5f);
    [SerializeField] private Vector3 shieldBashHitboxSize = new Vector3(3f, 2f, 2.5f);
    [Tooltip("How far it throws itself forward behind the shield as the bash lands.")]
    [SerializeField] private float shieldBashLunge = 1.6f;
    [Tooltip("The warning: a gleam on the shield as it winds up.")]
    [SerializeField] private GameObject shieldGlintFx;
    [Tooltip("Where the bash lands: shockwave, sparks and dust.")]
    [SerializeField] private GameObject shieldBashFx;

    [Header("AI Settings (Broken Shield)")]
    [SerializeField] private float attackDistance = 2.5f;
    [SerializeField][Range(0f, 1f)] private float heavyAttackChance = 0.3f;

    [Header("Animation Settings")]
    [SerializeField] private string locomotionStateName = "Locomotion";
    [SerializeField] private float locomotionBlendDuration = 0.1f;

    [Header("Shield Block Settings")]
    [SerializeField] private float shieldBlockWindow = 0.1f;

    private bool shieldBroken;
    private bool isShieldRecovering;
    protected override bool PackFit => !shieldBroken && !isShieldRecovering; // no shield to kneel behind, or busy getting it back
    private bool isBlocking;
    private float shieldBashTimer;

    private float aiDecisionTimer;
    private float aiDecisionInterval = 0.4f;

    private float lastShieldBlockTime;
    private int lastShieldBlockHitboxId = -1;
    private int locomotionStateHash;

    protected static readonly int AnimBlock = Animator.StringToHash("Block");
    protected static readonly int AnimBlockHit = Animator.StringToHash("BlockHit");

    protected override void Start()
    {
        base.Start();
        ResetShieldBashTimer();
        locomotionStateHash = Animator.StringToHash(locomotionStateName);
    }

    protected override void Update()
    {
        if (!isEngaged)
        {
            isBlocking = false;
        }

        if (shieldBroken)
        {
            UpdateBrokenBehavior();
            return;
        }

        base.Update();
        if (InPackMove) return; // in a move with another (BaseEnemy.Pack): its own thinking waits

        if (IsDead() || isStunned || isInHitStun) return;
        if (!isAware || !isEngaged) return;

        if (!isAttacking)
        {
            BeginBlock();
        }

        if (isAttacking || isShieldRecovering) return;

        float distance = GetDistanceToPlayer();
        if (distance > attackRange)
        {
            InterruptBlockForMovement();
            ChasePlayer();
            FacePlayer();
            return;
        }

        shieldBashTimer -= Time.deltaTime;
        if (shieldBashTimer <= 0f)
        {
            ResetShieldBashTimer();
            ShieldBash();
        }
    }

    private void UpdateBrokenBehavior()
    {
        base.Update();

        if (IsDead() || isStunned || isInHitStun) return;
        if (!isAware || !isEngaged) return;
        if (isAttacking) return;

        aiDecisionTimer -= Time.deltaTime;
        if (aiDecisionTimer <= 0f)
        {
            aiDecisionTimer = aiDecisionInterval + Random.Range(-0.1f, 0.1f);
            MakeBasicDecision();
        }
    }

    protected override void ContinueCombat()
    {
        if (shieldBroken)
        {
            return;
        }

        if (isAttacking || isStunned || isInHitStun || isShieldRecovering) return;

        float distance = GetDistanceToPlayer();
        if (distance > attackRange)
        {
            InterruptBlockForMovement();
            ChasePlayer();
        }
        else
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
        }

        FacePlayer();
        BeginBlock();
    }

    protected override void CheckEngagement()
    {
        if (shieldBroken)
        {
            base.CheckEngagement();
            return;
        }

        if (player == null) return;

        float distance = GetDistanceToPlayer();
        if (distance <= engagementRange)
        {
            isEngaged = true;
            hasOpenedWithCharge = true;
        }
        else if (isAware && !isAttacking)
        {
            ChasePlayer();
            FacePlayer();
        }
    }

    private void MakeBasicDecision()
    {
        if (isAttacking || isStunned) return;

        float distance = GetDistanceToPlayer();

        if (distance <= attackDistance)
        {
            HeavyAttack();
        }
        else
        {
            ChasePlayer();
            FacePlayer();
        }
    }

    private void ShieldBash()
    {
        if (!CanPerformAction()) return;

        if (shieldBroken)
        {
            HeavyAttack();
            return;
        }

        isBlocking = false;
        isAttacking = true;
        attackCooldownTimer = attackCooldown;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;

        FacePlayerImmediate();
        animator?.SetTrigger(AnimLightAttack);
        PlayAttackSound();
        if (shieldGlintFx != null) Destroy(Instantiate(shieldGlintFx, ShieldFront, transform.rotation, transform), 1.5f);
    }

    private Vector3 ShieldFront => transform.TransformPoint(new Vector3(0f, shieldBashHitboxOffset.y, 0.7f));

    private void BeginBlock()
    {
        if (isBlocking) return;

        isBlocking = true;
        animator?.SetTrigger(AnimBlock);
    }

    private void InterruptBlockForMovement()
    {
        if (!isBlocking) return;

        isBlocking = false;
        animator?.ResetTrigger(AnimBlock);

        if (animator == null || string.IsNullOrEmpty(locomotionStateName)) return;
        if (!animator.HasState(0, locomotionStateHash)) return;

        animator.CrossFadeInFixedTime(locomotionStateHash, locomotionBlendDuration);
    }

    private void ResetShieldBashTimer()
    {
        shieldBashTimer = shieldBashInterval + Random.Range(-shieldBashIntervalVariance, shieldBashIntervalVariance);
        if (shieldBashTimer < 0.5f) shieldBashTimer = 0.5f;
    }

    public void OnShieldBroken()
    {
        if (shieldBroken) return;

        shieldBroken = true;
        isShieldRecovering = false;
        isAttacking = false;
        isBlocking = false;

        animator?.ResetTrigger(AnimLightAttack);
        animator?.ResetTrigger(AnimBlock);

        ResetShieldBashTimer();
        animator?.SetTrigger(AnimBlockHit);
    }

    public void OnShieldBashHit()
    {
        if (shieldBroken) return;
        // Behind the shield, it throws itself forward: the bash closes the gap, hurts, and knocks the knight back.
        if (navAgent != null && navAgent.isOnNavMesh) navAgent.Move(transform.forward * shieldBashLunge);
        Vector3 front = ShieldFront;
        if (shieldBashFx != null) Destroy(Instantiate(shieldBashFx, front, transform.rotation), 3f);
        EnemyFx.Impact(new Vector3(front.x, transform.position.y + 0.05f, front.z), 1.8f, EnemyFx.Fire);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Foes/Shield_Bash", front);
        TryDamagePlayerHitbox(shieldBashDamage, 100, shieldBashHitboxOffset, shieldBashHitboxSize);
    }

    public void OnShieldBashEnd()
    {
        if (shieldBroken) return;
        isAttacking = false;
        StartCoroutine(ShieldRecoveryRoutine());
    }

    private IEnumerator ShieldRecoveryRoutine()
    {
        isShieldRecovering = true;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;

        yield return new WaitForSeconds(shieldRecoveryDuration);

        isShieldRecovering = false;
        OnAttackEnd();
    }

    public override void ApplyStun(float duration)
    {
        isBlocking = false;
        base.ApplyStun(duration);
    }

    public void RegisterShieldHit(HitboxController hitbox)
    {
        if (shieldBroken || hitbox == null) return;

        lastShieldBlockHitboxId = hitbox.GetInstanceID();
        lastShieldBlockTime = Time.time;
    }

    public bool IsShieldBlockingHit(HitboxController hitbox)
    {
        if (shieldBroken || hitbox == null) return false;
        if (lastShieldBlockHitboxId != hitbox.GetInstanceID()) return false;

        return Time.time - lastShieldBlockTime <= shieldBlockWindow;
    }
}
