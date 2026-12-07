using UnityEngine;
using System.Collections.Generic;

public class HitboxController : MonoBehaviour
{
    private Collider _collider;

    [Header("Visuals")]
    public TrailRenderer PunchTrail;


    //states passed from combat manager
    public int CurrentDamage => _currentDamage;
    private int _currentDamage;
    private int _currentPoiseDamage;
    private CombatInput _currentAttackType;
    [SerializeField] private Animator _playerAnimator;

    private HashSet<GameObject> _alreadyHit = new HashSet<GameObject>();

    private void Awake()
    {
        /*if(bloodEffectPrefab == null)
        {
            Debug.LogError("Blood effect prefab not assigned in HitboxController.");
        }*/
        _collider = GetComponent<Collider>();
        _collider.isTrigger = true;
        _collider.enabled = false;
    }

    private AttackPassive _passive;
    private ElementType _element; // this fist's gauntlet's element, for reactions with the other fist

    public void EnableCollider(int damage, int poise, CombatInput attackType, ElementType element, AttackPassive passive = default)
    {
        _alreadyHit.Clear();
        _passive = passive;
        _element = element;
        _currentDamage = damage;
        _currentPoiseDamage = poise;
        _currentAttackType = attackType;
        _collider.enabled = true;

        if(PunchTrail != null)
        {
            SetTrailColor(element);
            PunchTrail.Clear();
            PunchTrail.emitting = true;
        }
    }

    // A Conduit hand's hit gives back mana; a Bloodbound one's heals.
    private const float LightHitstop = 0.05f;    // his own pause as a light punch lands
    private const float ConduitManaShare = 0.2f; // of a skill's cost

    private void StyleOnHit(BaseEnemy enemy)
    {
        if (_passive.Style == GauntletStyle.Conduit && GetComponentInParent<PlayerMana>() is PlayerMana mana)
            mana.RestoreMana(mana.SkillCost * ConduitManaShare);
        else if (_passive.Style == GauntletStyle.Bloodbound && GetComponentInParent<PlayerCombat>() is PlayerCombat combat)
            combat.BloodHit(enemy, _currentDamage, _passive.Element);
    }

    /// <summary>The fist stopped by something that doesn't give (a shield): his own pause, and the knock of it.</summary>
    public void Recoil()
    {
        if (!_collider.enabled) return; // once a swing
        StartCoroutine(HitstopRoutine(_currentAttackType == CombatInput.Heavy ? 0.1f : 0.06f));
        Jolt(-0.08f);
    }

    // The camera nudged along the punch (or, less than nothing, back off it), and the pad shaking.
    private void Jolt(float nudge)
    {
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.root.forward * Mathf.Sign(nudge), Mathf.Abs(nudge));
        HitFeel.Rumble(0.3f, 0.5f, 0.1f);
    }

    public void DisableCollider()
    {
        Debug.Log("hitbox Disabled");
        _collider.enabled = false;

        if (PunchTrail != null)
        {
            PunchTrail.emitting = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Don't hit ourselves
        if(other.transform.root == transform.root) return;

        // A mirror to break, a ward to smash: something the fists can hit that isn't an enemy.
        IPunchable punchable = other.GetComponentInParent<IPunchable>();
        if (punchable != null)
        {
            if (_alreadyHit.Add(other.gameObject))
            {
                punchable.OnPunched(other.ClosestPoint(transform.position), _currentAttackType == CombatInput.Heavy);
                Jolt(_currentAttackType == CombatInput.Heavy ? 0.09f : 0.04f);
                FMODUnity.RuntimeManager.PlayOneShot("event:/Combat/Impact_Light", other.transform.position);
                StartCoroutine(HitstopRoutine(LightHitstop));
            }
            return;
        }

        ShieldHealth shieldHealth = other.GetComponentInParent<ShieldHealth>();
        if(shieldHealth != null)
        {
            shieldHealth.RegisterShieldHit(this);
            return;
        }

        // THE FIX: Search the object and its parents for the BaseEnemy script
        BaseEnemy enemyScript = other.GetComponentInParent<BaseEnemy>();

        if(enemyScript != null)
        {
            ShieldEnemy shieldEnemy = enemyScript as ShieldEnemy;
            if(shieldEnemy != null)
            {
                ShieldHealth blockingShield = shieldEnemy.GetComponentInChildren<ShieldHealth>();
                if(blockingShield != null && blockingShield.IsHitboxBlocked(_collider))
                {
                    blockingShield.RegisterShieldHit(this);
                    return;
                }

                if(shieldEnemy.IsShieldBlockingHit(this)) return;
            }

            GameObject enemyRoot = other.transform.root.gameObject;
            
            if(_alreadyHit.Add(enemyRoot))
            {
                HitFeel.InMelee = true; // BaseEnemy skips its own feedback; this hit plays the melee version below
                // Where on it the fist lands (its head hurts more, its legs less)...
                HurtZone zone = EnemyHurtZones.Of(enemyScript, _collider.bounds.center, out float zoneDamage);
                // ...and the way this fist is going as it lands: out from him, and across from its own side.
                Transform body = transform.root;
                Vector3 across = name.Contains("Right") ? -body.right : body.right; // (by its name: a cross ends up past his middle)
                enemyScript.StruckFrom(Vector3.ProjectOnPlane(enemyScript.transform.position - body.position, Vector3.up).normalized + across * 0.6f,
                    _currentAttackType == CombatInput.Heavy, zone);
                try { enemyScript.TakeDamage(Mathf.RoundToInt(_currentDamage * zoneDamage)); }
                finally { HitFeel.InMelee = false; }

                if (zone == HurtZone.Head) FoeFx.Play("Foe_HeadHit", _collider.bounds.center);
                HitFeel.EnemyHit(enemyScript, enemyScript.IsDead() ? HitStrength.Kill : zone == HurtZone.Head ? HitStrength.Heavy
                    : _currentAttackType == CombatInput.Heavy ? HitStrength.Heavy : HitStrength.Light);

                Vector3 spawnPosition = other.ClosestPoint(transform.position);
                Vector3 punchDirection = (other.transform.position - transform.position).normalized;
                punchDirection += new Vector3(Random.Range(-0.1f, 0.1f), 1.1f, Random.Range(-0.1f, 0.1f));
                
                enemyScript.SpawnHitVFX(spawnPosition, punchDirection);

                // Passive skill gem in this fist's gauntlet: burn / chain lightning / frost.
                AttackPassiveEffects.OnHit(_passive, enemyScript, _currentDamage, _currentAttackType, this);
                // Two gauntlets of different elements: this one's builds up, and reacts with the other's.
                ElementReactions.OnPunch(this, _element, _passive, enemyScript, _currentDamage, _currentAttackType == CombatInput.Heavy);
                StyleOnHit(enemyScript);

                if (_currentAttackType == CombatInput.Heavy)
                {
                    FMODUnity.RuntimeManager.PlayOneShot("event:/Combat/Impact_Heavy", other.transform.position);
                    StartCoroutine(HitstopRoutine(0.1f));
                }
                else if (_currentAttackType == CombatInput.Light)
                {
                    FMODUnity.RuntimeManager.PlayOneShot("event:/Combat/Impact_Light", other.transform.position);
                    StartCoroutine(HitstopRoutine(LightHitstop));
                }

                if (MetricsTracker.Instance != null)
                {
                    MetricsTracker.Instance.RecordMeleeHit(_currentAttackType, _currentDamage);
                }
                
                Debug.Log($"<color=orange>Successfully Damaged {enemyRoot.name} for {_currentDamage}</color>");
            }
        }
    }

    private System.Collections.IEnumerator HitstopRoutine(float duration)
    {
        FreezeForHitstop();
        yield return new WaitForSecondsRealtime(duration); // real time, or the slow world after a parry stretches it
        UnfreezeFromHitstop();
    }

    private void FreezeForHitstop()
    {
        if(_playerAnimator != null) _playerAnimator.speed = 0f;
    }

    private void UnfreezeFromHitstop()
    {
        if(_playerAnimator != null) _playerAnimator.speed = 1f;
    }

    private void SetTrailColor(ElementType element)
    {
        // Adjust these colors to match your game's art style!
        Color trailColor = Color.white; // Default

        switch (element)
        {
            case ElementType.Fire: trailColor = new Color(1f, 0.3f, 0f); break; // Orange-Red
            case ElementType.Ice: trailColor = new Color(0f, 0.5f, 1f); break; // Blue
            case ElementType.Earth: trailColor = new Color(0.6f, 0.3f, 0.1f); break; // Brown/Green
            case ElementType.Lightning: trailColor = new Color(1f, 0.9f, 0.1f); break; // Yellow
            case ElementType.Wind: trailColor = new Color(0.6f, 0.9f, 0.9f); break; // Cyan/White
        }

        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(trailColor, 0.0f), new GradientColorKey(trailColor, 1.0f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) } // Fades to 0 alpha at the tail
        );
        PunchTrail.colorGradient = gradient;
    }

    
}
