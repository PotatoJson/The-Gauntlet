using UnityEngine;

public class BiterEnemy : BaseEnemy
{
    protected override string HurtEvent => "event:/Foes/Biter_Hurt";

    [Header("Biter Enemy Settings")]
    [SerializeField] private float biteRange = 2.5f;

    [Header("Bleeding")]
    [Tooltip("A bite that lands makes the knight bleed: this much health a second (scaled with the level's damage)...")]
    [SerializeField] private float bleedPerSecond = 3f;
    [Tooltip("...for this long. Another bite starts it over.")]
    [SerializeField] private float bleedSeconds = 4f;
    [Tooltip("Blood thrown out where a bite lands.")]
    [SerializeField] private GameObject biteBloodFx;
    [Tooltip("Drips off the knight while he bleeds.")]
    [SerializeField] private GameObject bleedFx;

    private float aiDecisionTimer;
    private float aiDecisionInterval = 0.4f;

    protected override void Start()
    {
        base.Start();
        // Immediately tell the base class we've "opened" so it never forces a charge attack on us
        hasOpenedWithCharge = true;
    }

    protected override void Update()
    {
        base.Update();
        if (InPackMove) return; // in a move with another (BaseEnemy.Pack): its own thinking waits

        if (IsDead() || isStunned || isInHitStun) return;

        // Don't do anything until aware and engaged
        if (!isAware || !isEngaged) return;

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
        // It's handled entirely by MakeDecision() for this enemy.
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

        if (distance > biteRange)
        {
            ChasePlayer();
            FacePlayer();
        }
        else
        {
            if (navAgent != null)
            {
                navAgent.isStopped = true;
                navAgent.velocity = Vector3.zero;
            }

            FacePlayerImmediate();
            LightAttack();
        }
    }

    // The bite lands: snapping jaws at the mouth.
    protected override string AttackEvent => null; // the bite sound lands with the bite, below

    protected override void OnMeleeHitFx(bool heavy)
    {
        EnemyFx.Bite(transform.TransformPoint(lightAttackHitboxOffset) + Vector3.up * 0.2f);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Foes/Biter_Snap", transform.position);
    }

    protected override void OnLightAttackLanded()
    {
        if (playerHealth == null) return;
        Vector3 chest = playerHealth.transform.position + Vector3.up * 1.1f;
        if (biteBloodFx != null) Destroy(Instantiate(biteBloodFx, chest, Quaternion.LookRotation(chest - transform.position)), 2f);
        playerHealth.Bleed(bleedPerSecond * DamageScale, bleedSeconds, gameObject, bleedFx);
    }

    public void OnDieAnimationEnd()
    {
        Destroy(gameObject);
    }
}
