using UnityEngine;

/// <summary>
/// A small, fast fireball thrown from the palm: straight at full speed, curving only a little toward the lock-on target.
/// It bursts on the first enemy or wall it touches: the hit, a small splash on whoever stands close, and a burn on the
/// one it hit.
/// </summary>
public class FireballProjectile : BaseSkillProjectile
{
    [Header("Fire")]
    [Tooltip("How quickly it curves toward the lock-on target (none without one)")]
    public float HomingTurn = 3f;
    public float SplashRadius = 1.5f;
    [Tooltip("Of the hit, to the others in the splash")]
    public float SplashShare = 0.4f;

    [Tooltip("Of the hit, every second, on the enemy it hit: it grows with the player's damage and the gem's tier")]
    public float BurnShare = 0.06f;
    public float BurnDuration = 3f;

    public GameObject MuzzleVFX;  // at the palm, as it leaves
    public GameObject ImpactVFX;

    private bool _burst;
    private Vector3 _aimOffset; // from the target's position to the point the lock-on reticle marks on it

    public override void Initialize(float playerDamage, float playerPoise, Transform target = null)
    {
        base.Initialize(playerDamage, playerPoise, target);
        if (_target != null)
        {
            // Straight at the reticle's point (the enemy's middle, whatever its size), not a fixed height off its feet.
            PlayerCamera cam = PlayerCamera.Instance;
            _aimOffset = cam != null && cam.currentLockOnTarget == _target && cam.LockOnPoint(out Vector3 mid, out _)
                ? mid - _target.position : Vector3.up * 1f;
            transform.rotation = Quaternion.LookRotation(_target.position + _aimOffset - transform.position);
            _rb.linearVelocity = transform.forward * Speed;
        }
        if (MuzzleVFX != null) Destroy(Instantiate(MuzzleVFX, transform.position, transform.rotation), 1f);
    }

    private void FixedUpdate()
    {
        if (_rb == null) return;

        if (_target != null)
        {
            Vector3 to = _target.position + _aimOffset - transform.position;
            if (to.sqrMagnitude > 0.01f)
                _rb.MoveRotation(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), HomingTurn * Time.fixedDeltaTime));
        }
        _rb.linearVelocity = transform.forward * Speed;
    }

    protected override void OnTriggerEnter(Collider other)
    {
        if (_burst || PassesThrough(other)) return;
        _burst = true;

        if (ImpactVFX != null) Destroy(Instantiate(ImpactVFX, transform.position, Quaternion.identity), 2f);

        other.TryGetComponent(out BaseEnemy struck);
        if (struck != null && !struck.IsDead())
        {
            Hit(struck, _calculatedDamage, ElementReactions.SkillHits);
            if (!struck.IsDead())
                StatusManager.For(struck).ApplyStatus(new BurnStatus(Mathf.Max(1f, _calculatedDamage * BurnShare), BurnDuration, AttackPassiveEffects.BurnStacks(Gem)));
        }

        var splashed = new System.Collections.Generic.HashSet<BaseEnemy> { struck };
        foreach (Collider near in Physics.OverlapSphere(transform.position, SplashRadius))
        {
            if (near.TryGetComponent(out BaseEnemy enemy) && splashed.Add(enemy) && !enemy.IsDead())
                Hit(enemy, _calculatedDamage * SplashShare, ElementReactions.SkillSplashHits);
        }
        Destroy(gameObject);
    }
}
