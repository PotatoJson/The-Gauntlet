using UnityEngine;
using System.Collections.Generic;

public class PhysicalProjectile : BaseSkillProjectile
{
    private int _pierceCount = 0;
    public int MaxPierces = 2;
    [Header("Shockwave Specifics")]
    [Tooltip("Visual effect to spawn when slicing through an enemy")]
    public GameObject PierceVFX;

    private HashSet<BaseEnemy> _alreadyHit = new HashSet<BaseEnemy>();

    protected override void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) return;

        if (other.TryGetComponent<BaseEnemy>(out BaseEnemy enemyScript))
        {
            if (!enemyScript.IsDead() && _alreadyHit.Add(enemyScript))
            {
                Hit(enemyScript, _calculatedDamage, ElementReactions.SkillHits);
                _pierceCount++;

                if(_pierceCount >= MaxPierces)
                {
                    Destroy(gameObject);
                }
                if (PierceVFX != null)
                {
                    Instantiate(PierceVFX, other.transform.position, Quaternion.identity);
                }
            }
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Environment"))
        {
            Destroy(gameObject);
        }
    }
}
