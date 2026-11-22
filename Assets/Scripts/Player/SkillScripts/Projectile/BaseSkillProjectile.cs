using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public abstract class BaseSkillProjectile : MonoBehaviour
{
    [Header("Base Projectile Stats")]
    public float Speed = 20f;
    public float Lifetime = 5f;

    [Tooltip("Multiplier for the player's base damage (e.g., 1.5 = 150% damage)")]
    public float DamageMultiplier = 1f;

    protected float _calculatedDamage;
    protected int _calculatedPoise;
    protected Transform _target;
    protected Rigidbody _rb;
    private float _expiresAt;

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

    /// <summary>How much longer or harder its element's effect is at the skill gem's tier.</summary>
    protected float TierStrength => GemTierInfo.SkillDamageMultiplier(_tier);

    /// <summary>It hits this enemy: the damage, and its element built up by this many hits' worth.</summary>
    protected void Hit(BaseEnemy enemy, float damage, float hits)
    {
        if (enemy.IsDead()) return;
        enemy.TakeDamage(damage);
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

        // This is the default targetting system for Physical, Ice, and Lightning projectiles
        if (_target != null)
        {
            Vector3 aimPoint = _target.position + (Vector3.up * 1.4f);

            float flatDistance = Vector2.Distance(
                new Vector2(transform.position.x, transform.position.z),
                new Vector2(aimPoint.x, aimPoint.z)
            );
            //make sure enemy is far enough away to actually use the aiming math
            if (flatDistance < 3f)
            {
                Vector3 flatForward = transform.forward;
                flatForward.y = 0;
                if (flatForward != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(flatForward);
                }
            }
            else
            {
                transform.LookAt(aimPoint);
            }
        }

        if (_rb != null)
        {
            _rb.linearVelocity = transform.forward * Speed;
        }

        Destroy(gameObject, Lifetime);
        _expiresAt = Time.time + Lifetime;
    }

    // Every projectile ends by destroying itself when it hits something, so this covers them all. Running out of
    // lifetime in mid-air, or the level unloading, stays silent.
    private void OnDestroy()
    {
        if (_expiresAt > 0f && Time.time < _expiresAt - 0.05f && gameObject.scene.isLoaded)
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/Skills/Skill_Impact", transform.position);
        }
    }

    protected abstract void OnTriggerEnter(Collider other);
}
