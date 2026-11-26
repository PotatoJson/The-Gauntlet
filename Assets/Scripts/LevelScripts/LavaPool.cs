using System.Collections;
using UnityEngine;

/// <summary>
/// A lava pool the player can survive: it burns hard while he wades in it (a third of his health a second), there's a
/// floor under it so he doesn't sink, and walking into the bank hauls him up out of it, even where the bank is taller
/// than a step. Goes on the lava's trigger box (in place of the DeathZone that used to restart the level).
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class LavaPool : MonoBehaviour
{
    [Tooltip("How deep he stands in it.")]
    [SerializeField] private float wadeDepth = 0.6f;
    [Tooltip("Share of his max health burned per second.")]
    [SerializeField] private float burnPerSecond = 0.3f;
    [Tooltip("Tallest bank he can haul himself up, in metres.")]
    [SerializeField] private float maxClimb = 7f;
    [Tooltip("Burns only while his feet are within this height of the trigger's bottom, in metres, so a bridge over a shallow " +
             "channel stays safe. 0: anywhere in the trigger.")]
    [SerializeField] private float burnBelow = 0f;
    [Tooltip("Flames on the player while he's in it (looping).")]
    [SerializeField] private ParticleSystem burnFxPrefab;

    private const float Tick = 0.25f;
    private const float HurtSoundEvery = 0.8f;

    private float _surface, _bottom;
    private PlayerHealth _player;
    private CharacterController _controller;
    private ParticleSystem _burnFx;
    private float _tick, _sound;
    private bool _climbing;

    private void Awake()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        Bounds b = box.bounds;
        _surface = b.max.y;
        _bottom = b.min.y;

        // The bed: solid, a wade below the surface, the size of the pool.
        var bed = new GameObject("Lava Bed").AddComponent<BoxCollider>();
        bed.transform.SetParent(transform.parent, false);
        bed.transform.position = new Vector3(b.center.x, _surface - wadeDepth - 0.5f, b.center.z);
        bed.size = new Vector3(b.size.x, 1f, b.size.z);
        bed.gameObject.layer = gameObject.layer;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        _player = other.GetComponentInParent<PlayerHealth>();
        _controller = _player != null ? _player.GetComponent<CharacterController>() : null;
        _tick = 0f; // the first lick of it lands at once
        _sound = 0f;
        if (burnFxPrefab != null && _player != null && _burnFx == null)
        {
            _burnFx = Instantiate(burnFxPrefab, _player.transform);
            _burnFx.transform.localPosition = Vector3.up * 0.2f;
        }
        if (_burnFx != null) _burnFx.Play();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player") || _climbing) return;
        Leave();
    }

    private void Leave()
    {
        _player = null;
        if (_burnFx != null) _burnFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Update()
    {
        if (_player == null) return;
        if (_player.IsDead) { Leave(); return; }

        // Over the channel on a bridge (or jumping it): no burn until his feet are down in it.
        bool inIt = burnBelow <= 0f || _controller == null || _controller.bounds.min.y < _bottom + burnBelow;
        if (_burnFx != null && inIt != _burnFx.isEmitting)
        {
            if (inIt) _burnFx.Play();
            else _burnFx.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        if (!inIt) { _tick = 0f; return; }

        _tick -= Time.deltaTime;
        if (_tick <= 0f)
        {
            _tick += Tick;
            _player.Burn(_player.MaxHealth * burnPerSecond * Tick, gameObject);
        }
        _sound -= Time.deltaTime;
        if (_sound <= 0f)
        {
            _sound = HurtSoundEvery;
            FMODUnity.RuntimeManager.PlayOneShot("event:/Player/Player_Hurt", _player.transform.position);
        }

        if (!_climbing && _controller != null && _controller.enabled) TryClimbOut();
    }

    // Walking into the bank: find its top, and if he fits up there, haul him onto it.
    private void TryClimbOut()
    {
        // Facing a bank he can get up is enough: nobody stands in lava on purpose. (Pushing into it stops him dead, so
        // his speed can't say he's trying.)
        Vector3 dir = _player.transform.forward;
        dir.y = 0f;
        dir.Normalize();

        Vector3 feet = _player.transform.position;
        feet.y = _controller.bounds.min.y; // the knight's pivot isn't at his feet
        if (feet.y > _surface + 0.2f) return; // already up and out

        if (FindLanding(feet, dir, _controller.radius, _controller.height, maxClimb, _player.transform, out Vector3 landing))
            StartCoroutine(ClimbOut(landing, dir));
    }

    private static readonly float[] Reach = { 0.3f, 0.7f, 1.2f, 1.8f };
    private static readonly float[] Heights = { 0.4f, 1.0f, 1.6f };

    /// <summary>
    /// Where he'd stand after hauling himself up the bank in front of him: a bank within arm's reach, a flat top no
    /// more than <paramref name="maxClimb"/> above his feet, and room for him up there. The first spot that works, a
    /// little further onto the bank each try (a bank's lip is often a sloping rock).
    /// </summary>
    public static bool FindLanding(Vector3 feet, Vector3 dir, float radius, float height, float maxClimb, Transform self, out Vector3 landing)
    {
        landing = default;
        // The bank at knee, waist or chest height (an overhang can stop him before his knees reach the rock).
        RaycastHit wall = default;
        bool any = false;
        foreach (float up in Heights)
        {
            if (!Physics.Raycast(feet + Vector3.up * up, dir, out RaycastHit hit, radius + 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (self != null && hit.collider.transform.IsChildOf(self)) continue;
            if (!any || hit.distance < wall.distance) { wall = hit; any = true; }
        }
        if (!any) return false;

        foreach (float reach in Reach)
        {
            Vector3 over = wall.point + dir * (radius + reach);
            if (!Physics.Raycast(over + Vector3.up * (maxClimb + 0.5f), Vector3.down, out RaycastHit top, maxClimb + 1f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float rise = top.point.y - feet.y;
            if (rise < 0.3f || rise > maxClimb || top.normal.y < 0.6f) continue;

            Vector3 at = top.point + Vector3.up * 0.05f;
            if (Physics.CheckCapsule(at + Vector3.up * (radius + 0.1f), at + Vector3.up * (height - radius), radius * 0.85f, ~0, QueryTriggerInteraction.Ignore)) continue;
            landing = at;
            return true;
        }
        return false;
    }

    private IEnumerator ClimbOut(Vector3 landing, Vector3 dir)
    {
        _climbing = true;
        PlayerHealth player = _player;
        Transform t = player.transform;
        landing.y += t.position.y - _controller.bounds.min.y; // feet on the bank, wherever his pivot is
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = false;
        _controller.enabled = false;

        // Up the face of the bank, then over the lip.
        Vector3 start = t.position;
        Vector3 lip = new Vector3(start.x, landing.y + 0.15f, start.z) + dir * 0.15f;
        float upTime = Mathf.Lerp(0.18f, 0.4f, Mathf.InverseLerp(0.5f, maxClimb, lip.y - start.y));
        for (float e = 0f; e < upTime; e += Time.deltaTime)
        {
            t.position = Vector3.Lerp(start, lip, Mathf.SmoothStep(0f, 1f, e / upTime));
            yield return null;
        }
        for (float e = 0f; e < 0.14f; e += Time.deltaTime)
        {
            t.position = Vector3.Lerp(lip, landing, e / 0.14f);
            yield return null;
        }
        t.position = landing;
        FMODUnity.RuntimeManager.PlayOneShot("event:/Player/Player_Land", landing);

        _controller.enabled = true;
        if (movement != null) movement.enabled = true;
        _climbing = false;
        if (_controller.bounds.min.y > _surface) Leave();
    }

    private void OnDisable()
    {
        if (_burnFx != null) Destroy(_burnFx.gameObject);
    }
}
