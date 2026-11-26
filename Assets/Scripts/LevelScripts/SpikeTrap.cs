using System.Collections;
using UnityEngine;

/// <summary>
/// A pressure plate with spikes under it. Step on it and it clicks, the points show in the holes for a moment, then the
/// spikes shoot up and hurt whoever is still standing on it (a roll's i-frames dodge it, as for any hit). They sink back
/// and the plate re-arms. The plate and the spikes are the model's two children; the trigger is the plate's area.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class SpikeTrap : MonoBehaviour
{
    [SerializeField] private Transform spikes;
    [Tooltip("Share of the player's max health a hit takes.")]
    [SerializeField] private float damage = 0.15f;
    [Tooltip("From the click to the spikes coming up: the time there is to get off.")]
    [SerializeField] private float warning = 0.45f;
    [SerializeField] private float upFor = 0.9f;
    [SerializeField] private float rearm = 1.2f;
    [Tooltip("How far the spikes rise, and how far they peek out as the warning.")]
    [SerializeField] private float rise = 0.7f, peek = 0.12f;

    private const string ClickSound = "event:/Environment/Gate_Open";
    private const string SpikeSound = "event:/Environment/Spike_Trap";

    private BoxCollider _area;
    private Vector3 _down;
    private bool _busy;

    private void Awake()
    {
        _area = GetComponent<BoxCollider>();
        _area.isTrigger = true;
        _down = spikes.localPosition;
    }

    // Stay, not Enter: someone still standing on it when it re-arms sets it off again.
    private void OnTriggerStay(Collider other)
    {
        if (!_busy && other.CompareTag("Player")) StartCoroutine(Spring());
    }

    private IEnumerator Spring()
    {
        _busy = true;
        FMODUnity.RuntimeManager.PlayOneShot(ClickSound, transform.position);
        yield return Move(_down + Vector3.up * peek, 0.06f);
        yield return new WaitForSeconds(warning);

        FMODUnity.RuntimeManager.PlayOneShot(SpikeSound, transform.position);
        yield return Move(_down + Vector3.up * rise, 0.07f);
        PlayerHealth player = StandingOnIt();
        if (player != null && !player.IsDead) player.TakeDamage(player.MaxHealth * damage, 40, gameObject);

        yield return new WaitForSeconds(upFor);
        yield return Move(_down, 0.5f);
        yield return new WaitForSeconds(rearm);
        _busy = false;
    }

    private IEnumerator Move(Vector3 to, float seconds)
    {
        Vector3 from = spikes.localPosition;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            spikes.localPosition = Vector3.Lerp(from, to, t / seconds);
            yield return null;
        }
        spikes.localPosition = to;
    }

    // The player, if any part of them is over the plate right now.
    private PlayerHealth StandingOnIt()
    {
        Bounds b = _area.bounds;
        foreach (Collider c in Physics.OverlapBox(b.center, b.extents, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
            if (c.CompareTag("Player")) return c.GetComponentInParent<PlayerHealth>();
        return null;
    }
}
