using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The palm throw every element shares: a small ball flying straight at its speed, curving a little toward the lock-on
/// target's reticle point. It bursts on the first wall, and on the first enemy unless <see cref="Strike"/> lets it fly
/// on. Each element changes only what a hit does (Strike) and what the burst does (Burst).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public abstract class BaseSkillProjectile : MonoBehaviour
{
    [Header("Base Projectile Stats")]
    public float Speed = 20f;
    public float Lifetime = 5f;

    [Tooltip("Multiplier for the player's base damage (e.g., 1.5 = 150% damage)")]
    public float DamageMultiplier = 1f;

    [Tooltip("How quickly it curves toward the lock-on target (none without one)")]
    public float HomingTurn = 3f;

    public GameObject MuzzleVFX;  // at the palm, as it leaves
    public GameObject ImpactVFX;

    protected float _calculatedDamage;
    protected int _calculatedPoise;
    protected Transform _target;
    protected Rigidbody _rb;
    private float _expiresAt;
    private bool _burst;
    private Vector3 _aimOffset; // from the target's position to the point the lock-on reticle marks on it
    private readonly HashSet<BaseEnemy> _struck = new HashSet<BaseEnemy>();

    // Whose it is: the gauntlet that cast it, for what its element does and builds up.
    private HitboxController _fist;
    private ElementType _element;
    private AttackPassive _gem;
    private int _tier = 1;

    /// <summary>Called before Initialize.</summary>
    public void CastFrom(HitboxController fist, ElementType element, AttackPassive gem, int tier)
    {
        _fist = fist;
        _element = element;
        _gem = gem;
        _tier = Mathf.Max(1, tier);
    }

    protected AttackPassive Gem => _gem;
    protected HitboxController Fist => _fist;

    /// <summary>How much longer or harder its element's effect is at the skill gem's tier.</summary>
    protected float TierStrength => GemTierInfo.SkillDamageMultiplier(_tier);

    /// <summary>It hits this enemy: the damage, and its element built up by this many hits' worth.</summary>
    protected void Hit(BaseEnemy enemy, float damage, float hits)
    {
        if (enemy.IsDead()) return;
        enemy.TakeDamage(damage);
        HitFeel.EnemyHit(enemy, enemy.IsDead() ? HitStrength.Kill : HitStrength.Heavy); // whatever its damage (BaseEnemy only reacts to a hard one)
        ElementReactions.OnHit(_fist, _element, _gem, enemy, damage, hits);
    }

    /// <summary>Something it passes through: the player, or a trigger (a room's, a chest's) that isn't an enemy.</summary>
    protected static bool PassesThrough(Collider other) =>
        other.CompareTag("Player") || (other.isTrigger && !other.TryGetComponent<BaseEnemy>(out _));

    protected static bool IsBoss(BaseEnemy enemy) => enemy is DemonBoss || enemy is HellLord || enemy is InkShadow;

    public virtual void Initialize(float playerDamage, float playerPoise, Transform target = null)
    {
        _calculatedDamage = playerDamage * DamageMultiplier;
        _calculatedPoise = Mathf.RoundToInt(playerPoise * DamageMultiplier);
        _target = target;
        _rb = GetComponent<Rigidbody>();

        if (_target != null)
        {
            // Straight at the reticle's point (the enemy's middle, whatever its size), not a fixed height off its feet.
            PlayerCamera cam = PlayerCamera.Instance;
            _aimOffset = cam != null && cam.currentLockOnTarget == _target && cam.LockOnPoint(out Vector3 mid, out _)
                ? mid - _target.position : Vector3.up * 1f;
            transform.rotation = Quaternion.LookRotation(_target.position + _aimOffset - transform.position);
        }
        _rb.linearVelocity = transform.forward * Speed;
        if (MuzzleVFX != null) Destroy(Instantiate(MuzzleVFX, transform.position, transform.rotation), 1f);

        Destroy(gameObject, Lifetime);
        _expiresAt = Time.time + Lifetime;
    }

    protected virtual void FixedUpdate()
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

    private void OnTriggerEnter(Collider other)
    {
        if (_burst || PassesThrough(other)) return;
        BaseEnemy struck = null;
        if (other.TryGetComponent(out BaseEnemy enemy))
        {
            if (enemy.IsDead() || !_struck.Add(enemy)) return;
            if (Strike(enemy)) return; // flies on
            struck = enemy;
        }
        _burst = true;
        if (ImpactVFX != null) Destroy(Instantiate(ImpactVFX, transform.position, Quaternion.identity), 2f);
        Burst(struck);
        Destroy(gameObject);
    }

    /// <summary>It hits this enemy. True to fly on through them.</summary>
    protected virtual bool Strike(BaseEnemy enemy)
    {
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        return false;
    }

    /// <summary>It bursts, on <paramref name="struck"/> or on a wall (null).</summary>
    protected virtual void Burst(BaseEnemy struck) { }

    // Every projectile ends by destroying itself when it hits something, so this covers them all. Running out of
    // lifetime in mid-air, or the level unloading, stays silent.
    private void OnDestroy()
    {
        if (_expiresAt > 0f && Time.time < _expiresAt - 0.05f && gameObject.scene.isLoaded)
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/Skills/Skill_Impact", transform.position);
        }
    }
}
