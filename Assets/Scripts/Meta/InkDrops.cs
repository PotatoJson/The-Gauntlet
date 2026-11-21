using UnityEngine;

/// <summary>
/// Money leaving a fallen enemy: glowing drops burst out, hang a moment, then stream into the knight, and the counter
/// ticks up as they land. In a run that's Obols (gold), the run's money; Soul Ink is earned quietly alongside and only
/// counted in the Library. The money itself is credited at once (a drop still in the air when he dies isn't lost); the
/// drops are only the show.
/// </summary>
public class InkDrops : MonoBehaviour
{
    public static readonly Color InkColour = new Color(0.62f, 0.22f, 1f);
    public static readonly Color InkHot = new Color(1f, 0.45f, 0.85f);
    public static readonly Color ObolColour = new Color(1f, 0.72f, 0.18f);
    public static readonly Color ObolHot = new Color(1f, 0.95f, 0.6f);

    private const float Burst = 0.35f;     // seconds flung outwards before they turn for the player
    private const float Homing = 18f;

    private ParticleSystem _ps;
    private ParticleSystem.Particle[] _parts;
    private Transform _player;
    private InkCounter.Currency _currency;
    private int _amount, _paid, _count;
    private float _age;

    /// <summary>Credits <paramref name="amount"/> and throws <paramref name="drops"/> drops from <paramref name="at"/>.</summary>
    public static void Spill(InkCounter.Currency currency, Vector3 at, int amount, int drops)
    {
        if (amount <= 0) return;
        if (currency == InkCounter.Currency.Ink) MetaProgress.AddInk(amount);
        else if (RunTracker.Instance != null) RunTracker.Instance.AddObols(amount);
        InkCounter.Pending(currency, amount);
        var go = new GameObject(currency + " Drops");
        go.transform.position = at;
        go.AddComponent<InkDrops>().Build(currency, amount, Mathf.Max(1, drops));
    }

    private void Build(InkCounter.Currency currency, int amount, int drops)
    {
        _currency = currency;
        _amount = amount;
        _count = drops;
        Color cold = currency == InkCounter.Currency.Ink ? InkColour : ObolColour;
        Color hot = currency == InkCounter.Currency.Ink ? InkHot : ObolHot;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        _player = p != null ? p.transform : null;

        _ps = gameObject.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.maxParticles = 64;
        var emission = _ps.emission;
        emission.enabled = false;

        var trails = _ps.trails;
        trails.enabled = true;
        trails.lifetime = 0.12f;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)));
        trails.colorOverLifetime = new ParticleSystem.MinMaxGradient(cold);

        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("ChargePulse/ChargePulse_Glow");
        renderer.trailMaterial = Resources.Load<Material>("ChargePulse/ChargePulse_Dot");

        for (int i = 0; i < drops; i++)
        {
            Vector3 v = Random.onUnitSphere * Random.Range(3f, 6f);
            v.y = Mathf.Abs(v.y) * 1.2f + 2f;
            _ps.Emit(new ParticleSystem.EmitParams
            {
                velocity = v,
                startSize = Random.Range(0.18f, 0.3f),
                startLifetime = 3f,
                startColor = Color.Lerp(cold, hot, Random.value * 0.5f),
            }, 1);
        }
        _parts = new ParticleSystem.Particle[64];
        MetaSounds.Play(MetaSounds.Ink, transform.position);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        int n = _ps.GetParticles(_parts);
        if (n == 0 && _age > 0.1f) { Pay(_count); Destroy(gameObject); return; }

        Vector3 target = _player != null ? _player.position + Vector3.up * 0.6f : transform.position;
        int landed = 0;
        for (int i = 0; i < n; i++)
        {
            ref ParticleSystem.Particle p = ref _parts[i];
            if (_age < Burst)
            {
                p.velocity *= 1f - 3f * Time.deltaTime; // the burst slows
                continue;
            }
            Vector3 to = target - p.position;
            if (to.magnitude < 0.45f || _player == null || _age > 2.5f)
            {
                p.remainingLifetime = 0f;
                landed++;
                continue;
            }
            float speed = Mathf.Min(Homing * (_age - Burst + 0.3f), 30f);
            p.velocity = Vector3.Lerp(p.velocity, to.normalized * speed, 10f * Time.deltaTime);
        }
        _ps.SetParticles(_parts, n);
        Pay(landed);
    }

    // Each drop that lands shows its share on the counter.
    private void Pay(int drops)
    {
        if (drops <= 0 || _paid >= _amount) return;
        int share = Mathf.Min(_amount - _paid, Mathf.CeilToInt(_amount * (float)drops / _count));
        _paid += share;
        InkCounter.Land(_currency, share);
    }
}
