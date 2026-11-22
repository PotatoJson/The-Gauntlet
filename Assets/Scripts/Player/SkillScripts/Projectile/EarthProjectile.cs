using UnityEngine;
using System.Collections.Generic;

public class EarthProjectile : BaseSkillProjectile
{
    [Header("The Throw")]
    public float UpwardThrowForce = 5f; // with nobody to throw it at, to make this feel like a throw instead of just spawning and moving
    public float AimRange = 20f;
    public float AimAngle = 40f;        // either side of straight ahead

    [Header("DirectHit Things")]
    public float KnockbackForce = 15f;
    //public int ExtraPoiseDmg = 30; when ever enemies can handle the incoming poise dmg

    [Header("Shrapnel Blast AOE")]
    public float AoERadius = 2.5f;
    [Range(0f, 1f)] public float AoEDamagePercentage = 0.3f; //30% of initial hit dmg

    [Header("Visuals")]
    public GameObject ImpactVFX;

    public override void Initialize(float playerDamage, float playerPoise, Transform target = null)
    {
        base.Initialize(playerDamage, playerPoise, target);

        if (_rb != null)
        {
            _rb.useGravity = true;
            Transform at = _target != null ? _target : NearestAhead();
            _rb.linearVelocity = at != null ? ThrowAt(at) : (transform.forward * Speed) + (Vector3.up * UpwardThrowForce);
        }
    }

    // Lobbed to come down on them, however near or far.
    private Vector3 ThrowAt(Transform target)
    {
        Vector3 to = target.position + Vector3.up * 1f - transform.position;
        float up = to.y;
        to.y = 0f;
        float seconds = Mathf.Max(0.15f, to.magnitude / Speed);
        Vector3 along = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
        if (along != Vector3.zero) transform.rotation = Quaternion.LookRotation(along);
        return to / seconds + Vector3.up * (up / seconds - 0.5f * Physics.gravity.y * seconds);
    }

    private Transform NearestAhead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        Transform nearest = null;
        float best = AimRange;
        foreach (Collider hit in Physics.OverlapSphere(transform.position, AimRange))
        {
            if (!hit.TryGetComponent<BaseEnemy>(out BaseEnemy enemy) || enemy.IsDead()) continue;
            Vector3 to = Vector3.ProjectOnPlane(enemy.transform.position - transform.position, Vector3.up);
            if (to.magnitude >= best || Vector3.Angle(forward, to) > AimAngle) continue;
            best = to.magnitude;
            nearest = enemy.transform;
        }
        return nearest;
    }

    protected override void OnTriggerEnter(Collider other)
    {
        if (PassesThrough(other)) return;
        if (ImpactVFX != null) Instantiate(ImpactVFX, transform.position, Quaternion.identity);

        HashSet<BaseEnemy> alreadyHit = new HashSet<BaseEnemy>();

        if (other.TryGetComponent<BaseEnemy>(out BaseEnemy directEnemy))
        {
            alreadyHit.Add(directEnemy);
            Hit(directEnemy, _calculatedDamage, ElementReactions.SkillHits);

            // If you add a knockback function to your enemies later
            // directEnemy.ApplyKnockback(transform.forward * KnockbackForce);
        }

        Collider[] hitColliders = Physics.OverlapSphere(transform.position, AoERadius);

        float aoeDamage = _calculatedDamage * AoEDamagePercentage;

        foreach (Collider hit in hitColliders)
        {
            if (hit.CompareTag("Player")) continue;

            if (hit.TryGetComponent<BaseEnemy>(out BaseEnemy splashEnemy))
            {
                if (alreadyHit.Add(splashEnemy)) Hit(splashEnemy, aoeDamage, ElementReactions.SkillSplashHits);
            }
        }
        Destroy(gameObject);
    }
}
