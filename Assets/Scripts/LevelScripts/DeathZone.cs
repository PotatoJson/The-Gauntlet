using UnityEngine;
using UnityEngine.SceneManagement;

public class DeathZone : MonoBehaviour
{
    [SerializeField, Tooltip("Kill the player and play the death screen instead of quietly putting them back on their feet")]
    private bool killsPlayer;

    private void OnTriggerEnter(Collider other)
    {
        // Checks if the object entering the zone has the "Player" tag
        if (other.CompareTag("Player"))
        {
            PlayerHealth health = other.GetComponentInParent<PlayerHealth>();
            if (health == null || health.IsDead) return; // a body falling on past: the death screen has it
            if (killsPlayer)
            {
                health.Kill(gameObject);
                return;
            }

            // Out of the map: back to the last solid ground. (Reloading the level put them at its start, and brought
            // back every room they'd cleared.)
            PlayerMovement movement = health.GetComponent<PlayerMovement>();
            if (movement != null && movement.SafeGround.HasValue)
            {
                movement.ResetMotion();
                health.TeleportTo(movement.SafeGround.Value, health.transform.eulerAngles.y);
                return;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
