using UnityEngine;
using System.Collections.Generic;

public class LightningProjectile : BaseSkillProjectile
{
    [Header("Lightning Chain Settings")]
    public int maxChains = 3;
    public float chainRadius = 8f;
    public float microStunDuration = 0.5f;
    public GameObject lightningHitVFX;

    private HashSet<BaseEnemy> _alreadyHit = new HashSet<BaseEnemy>();
    private const float BossStunScale = 0.4f;
    private int _chainsCompleted = 0;

    protected override void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) return;

        if (other.TryGetComponent<BaseEnemy>(out BaseEnemy initialEnemy))
        {
            if (!initialEnemy.IsDead() && _alreadyHit.Add(initialEnemy))
            {
                StrikeEnemy(initialEnemy, ((Vector3.up * 1.5f) + other.transform.position));
                if (_chainsCompleted < maxChains + (Gem.Resonant ? AttackPassiveEffects.ResonantJumps : 0))
                {
                    BaseEnemy nextTarget = FindNextTarget(transform.position);
                    if (nextTarget != null)
                    {
                        _chainsCompleted++;

                        // Re-aim the projectile at the new target
                        Vector3 aimDir = (nextTarget.transform.position + Vector3.up * 1f) - transform.position;
                        transform.rotation = Quaternion.LookRotation(aimDir);

                        if (_rb != null) _rb.linearVelocity = transform.forward * Speed;

                        return;
                    }
                }
                Destroy(gameObject);
            }
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Environment"))
        {
            Destroy(gameObject);
        }
    }

    private void StrikeEnemy(BaseEnemy enemy, Vector3 hitPos)
    {
        // The one it was thrown at, then each it leaps on to.
        Hit(enemy, _calculatedDamage, _chainsCompleted == 0 ? ElementReactions.SkillHits : ElementReactions.SkillSplashHits);
        if (!enemy.IsDead())
            StatusManager.For(enemy).ApplyStatus(new JoltedStatus(microStunDuration * (IsBoss(enemy) ? BossStunScale : 1f)));

        if (lightningHitVFX != null) Instantiate(lightningHitVFX, hitPos, Quaternion.identity);
    }

    private BaseEnemy FindNextTarget(Vector3 pos)
    {
        Collider[] colliders = Physics.OverlapSphere(pos, chainRadius);
        BaseEnemy closestEnemy = null;
        float closestDist = float.MaxValue;

        foreach (Collider col in colliders)
        {
            if (col.CompareTag("Player")) continue;
            if (col.TryGetComponent<BaseEnemy>(out BaseEnemy enemy))
            {
                if (!_alreadyHit.Contains(enemy) && !enemy.IsDead())
                {
                    float dist = Vector3.Distance(pos, enemy.transform.position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                        closestEnemy = enemy;
                    }
                }
            }
        }
        return closestEnemy;
    }

}
