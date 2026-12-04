using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Wind: it cuts through every enemy in its way, pushing each back a little, and stops only at a wall.</summary>
public class WindProjectile : BaseSkillProjectile
{
    [Header("Wind")]
    [Tooltip("How far it pushes an enemy of weight 1")]
    public float PushDistance = 1.5f;
    public float PushSeconds = 0.15f;

    protected override bool Strike(BaseEnemy enemy)
    {
        Hit(enemy, _calculatedDamage, ElementReactions.SkillHits);
        if (!enemy.IsDead() && !IsBoss(enemy) && enemy.TryGetComponent(out NavMeshAgent agent))
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            enemy.StartCoroutine(Push(agent, away * PushDistance / Mathf.Max(0.5f, enemy.weight), PushSeconds));
        }
        return true;
    }

    private static IEnumerator Push(NavMeshAgent agent, Vector3 by, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (agent == null || !agent.isOnNavMesh) yield break;
            // Through nextPosition, which stops at the navmesh's edge: a hit enemy moves by root motion, the agent's own
            // position updates off (BaseEnemy.OnAnimatorMove), so Move() would do nothing.
            agent.nextPosition = agent.transform.position + by * (Time.deltaTime / seconds);
            agent.transform.position = agent.nextPosition;
            yield return null;
        }
    }
}
