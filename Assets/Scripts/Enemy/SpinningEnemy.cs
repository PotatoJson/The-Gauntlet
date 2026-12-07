using UnityEngine;

public class SpinningEnemy : BaseEnemy
{
    protected override string HurtEvent => "event:/Foes/Spinner_Hurt";

    // The spinning enemy is its own kind of rush, so it ignores the group's attack tokens.
    protected override bool UsesAttackTokens => false;


    [Header("Spin Attack Damage")]
    [SerializeField] private float spinDamage = 10f;

    [Header("Spin Aggro Settings")]
    [SerializeField] private float spinAgroRange = 15f;

    [Header("Axe Spawn")]
    [SerializeField] private GameObject axePrefab;
    [SerializeField] private Transform axeSocket;

    [Header("Spin Fx")]
    [Tooltip("Flames whirling round it, throwing sparks, while the axe can hurt.")]
    [SerializeField] private GameObject whirlFx;

    [Header("Axe Hitbox")]
    [SerializeField] private AxeHitbox axeHitbox;

    private GameObject spawnedAxe;
    private bool hasAggroPosePlayed;
    private bool movementUnlocked;
    protected override bool PackFit => movementUnlocked && spawnedAxe != null; // not till it has taken up its axe

    private static readonly int AnimAggroPose = Animator.StringToHash("AggroPose");

    protected override void Update()
    {
        base.Update();
        // However it came to know of the player (seeing them, or woken by another's alarm), it takes up its axe first:
        // the end of that pose is what lets it move. An alarm used to skip it, and leave it standing for good.
        if (isAware && !hasAggroPosePlayed && !IsDead()) TriggerAggroPose();
        if (InPackMove) return; // in a move with another (BaseEnemy.Pack): its own thinking waits

        if (!isAware && !isEngaged && !isStunned && !isAttacking && !isCharging && !isInHitStun)
        {
            if (navAgent.isOnNavMesh)
            {
                navAgent.isStopped = true;
                navAgent.ResetPath();
                navAgent.velocity = Vector3.zero;
            }
        }
    }

    protected override void CheckEngagement()
    {
        if (player == null) return;

        float distance = GetDistanceToPlayer();

        if (distance <= spinAgroRange)
        {
            bool justEngaged = !isEngaged;
            isEngaged = true;
            hasOpenedWithCharge = true;

            if (justEngaged)
            {
                SpawnAxeIfNeeded();
            }
        }
        else if (isAware && movementUnlocked)
        {
            isEngaged = true;
            hasOpenedWithCharge = true;
            ChasePlayer();
            FacePlayer();
        }
    }

    protected override void ContinueCombat()
    {
        if (player == null || isStunned || isInHitStun || IsDead()) return;

        if (!movementUnlocked)
        {
            navAgent.isStopped = true;
            navAgent.velocity = Vector3.zero;
            return;
        }

        float distance = GetDistanceToPlayer();

        if (distance <= spinAgroRange)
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

    private void TriggerAggroPose()
    {
        if (hasAggroPosePlayed || animator == null) return;

        hasAggroPosePlayed = true;
        movementUnlocked = false;
        navAgent.isStopped = true;
        navAgent.velocity = Vector3.zero;

        SpawnAxeIfNeeded();
        animator.SetTrigger(AnimAggroPose);
    }

    // Animation event at the end of the aggro pose clip
    public void OnAggroPoseComplete()
    {
        movementUnlocked = true;
        isAware = true;
        isEngaged = true;
        hasOpenedWithCharge = true;

        if (player == null || isStunned || isInHitStun || !navAgent.isOnNavMesh) return;

        navAgent.isStopped = false;
        navAgent.speed = chaseSpeed;
        ChasePlayer();
        FacePlayer();
    }

    private void SpawnAxeIfNeeded()
    {
        if (spawnedAxe != null) return;

        if (axePrefab == null || axeSocket == null)
        {
            Debug.LogWarning($"{gameObject.name}: Axe spawn skipped (axePrefab or axeSocket missing).");
            return;
        }

        spawnedAxe = Instantiate(axePrefab, axeSocket);
        spawnedAxe.transform.localPosition = Vector3.zero;
        spawnedAxe.transform.localRotation = Quaternion.identity;

        axeHitbox = spawnedAxe.GetComponentInChildren<AxeHitbox>(true);
        if (axeHitbox == null)
        {
            Debug.LogWarning($"{gameObject.name}: Spawned axe has no AxeHitbox in children.");
        }
        else
        {
            Debug.Log($"{gameObject.name}: AxeHitbox found on spawned axe ({axeHitbox.gameObject.name}).");
        }
    }

    // The spin attack: a fast-turning ring at axe height plus a dust ring on the floor, only while the axe can hurt.
    private GroundFx _spinRing;
    private GroundFx _spinDust;
    private GameObject _whirlFx;

    private FMOD.Studio.EventInstance _whirl;
    private bool _whirling;

    private void StartWhirl()
    {
        StopWhirl();
        PlaySound("event:/Foes/Spinner_Spin"); // the wind-up, over the whirl that goes on
        _whirl = FMODUnity.RuntimeManager.CreateInstance("event:/Enemies/Spinner_Whirl");
        FMODUnity.RuntimeManager.AttachInstanceToGameObject(_whirl, gameObject);
        _whirl.start();
        _whirling = true;
    }

    private void StopWhirl()
    {
        if (!_whirling) return;
        _whirling = false;
        _whirl.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        _whirl.release();
    }

    // Dying switches this component off, and the whirl is a loop, so it can never be left running.
    private void OnDisable() => StopWhirl();

    private void BeginSpinFx()
    {
        EndSpinFx();
        StartWhirl();
        _spinRing = EnemyFx.Ring(transform, 2.2f, new Color(1f, 0.8f, 0.35f, 1f), 1.1f, 900f);
        _spinDust = EnemyFx.Ring(transform, 2.5f, EnemyFx.Fire, 0f, 140f);
        if (whirlFx != null) _whirlFx = Instantiate(whirlFx, transform.position, transform.rotation, transform);
        Invoke(nameof(EndSpinFx), 1.8f); // if a hit or stun cuts the animation short, the end event never comes
    }

    private void EndSpinFx()
    {
        CancelInvoke(nameof(EndSpinFx));
        StopWhirl();
        if (_spinRing != null) _spinRing.End();
        if (_spinDust != null) _spinDust.End();
        if (_whirlFx != null)
        {
            foreach (ParticleSystem part in _whirlFx.GetComponentsInChildren<ParticleSystem>()) part.Stop();
            _whirlFx.transform.SetParent(null, true); // the last of it burns out where it was
            Destroy(_whirlFx, 1.5f);
            _whirlFx = null;
        }
        _spinRing = _spinDust = null;
    }

    public void EnableAxeHitbox()
    {
        axeHitbox?.EnableHitbox(spinDamage);
        BeginSpinFx();
    }

    public void DisableAxeHitbox()
    {
        axeHitbox?.DisableHitbox();
        EndSpinFx();
    }

    public void OnSpinAttackEnd()
    {
        DisableAxeHitbox();
        OnAttackEnd();
    }


    public override void ChargeAttack() { }
}
