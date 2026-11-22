using UnityEngine;
using System.Collections.Generic;

public class IceProjectile : BaseSkillProjectile
{
    [Header("Ice Settings")]
    [Tooltip("Frost stacks it leaves: each slows a little, ten freeze (FrostStatus)")]
    public int frostStacks = 4;
    public GameObject pierceVFX;

    private HashSet<BaseEnemy> _alreadyHit = new HashSet<BaseEnemy>();

    protected override void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) return;
        if (other.TryGetComponent<BaseEnemy>(out BaseEnemy enemyScript))
        {
            if (!enemyScript.IsDead() && _alreadyHit.Add(enemyScript))
            {
                Hit(enemyScript, _calculatedDamage, ElementReactions.SkillHits);
                if (!enemyScript.IsDead())
                {
                    StatusManager status = StatusManager.For(enemyScript);
                    FrostStatus frost = status.Get<FrostStatus>();
                    if (frost == null) { frost = new FrostStatus(TierStrength); status.ApplyStatus(frost); }
                    frost.AddStacks(enemyScript, frostStacks, AttackPassiveEffects.FreezeAt(Gem));
                }

                if (pierceVFX != null)
                {
                    Instantiate(pierceVFX, other.transform.position, Quaternion.identity);
                }

            }
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Environment"))
        {
            Destroy(gameObject);
        }
    }
}
