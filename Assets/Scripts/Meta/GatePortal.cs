using System.Collections;
using UnityEngine;

/// <summary>
/// The hellgate's opening: a deep red glow, rings of fire spiralling into the dark at its heart, sparks drawn in, and
/// a light that breathes. Descending flares it, then the screen twists into it and the run begins.
/// </summary>
public class GatePortal : MonoBehaviour
{
    [SerializeField] private Vector3 centre = new Vector3(0f, 3.1f, -0.2f);
    [SerializeField] private float radius = 2.2f;
    public static readonly Color Fire = new Color(1f, 0.25f, 0.08f);
    public static readonly Color Deep = new Color(0.5f, 0.02f, 0.08f);

    private ParticleSystem _rings, _sparks, _core;
    private Light _light;
    private bool _going;

    private void Start()
    {
        Material ring = Resources.Load<Material>("ChargePulse/ChargePulse_Ring");
        Material glow = Resources.Load<Material>("ChargePulse/ChargePulse_Glow");
        Material dot = Resources.Load<Material>("ChargePulse/ChargePulse_Dot");

        _core = System("Core", glow, ParticleSystemRenderSpace.Local, 1.2f, 6f);
        var cm = _core.main;
        cm.startSize = radius * 2.6f;
        cm.startColor = new ParticleSystem.MinMaxGradient(Deep, Fire * 0.7f);
        var cs = _core.sizeOverLifetime;
        cs.enabled = true;
        cs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.85f), new Keyframe(0.5f, 1f), new Keyframe(1, 0.85f)));

        _rings = System("Rings", ring, ParticleSystemRenderSpace.Local, 1.6f, 2.2f);
        var rm = _rings.main;
        rm.startSize = radius * 2.3f;
        rm.startColor = new ParticleSystem.MinMaxGradient(Fire, new Color(1f, 0.6f, 0.2f));
        rm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var rs = _rings.sizeOverLifetime;
        rs.enabled = true;
        rs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.05f)));
        var rr = _rings.rotationOverLifetime;
        rr.enabled = true;
        rr.z = new ParticleSystem.MinMaxCurve(2.5f);

        _sparks = System("Sparks", dot, ParticleSystemRenderSpace.View, 1.1f, 40f);
        var sm = _sparks.main;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.15f), new Color(1f, 0.85f, 0.4f));
        var shape = _sparks.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 1.15f;
        shape.radiusThickness = 0.1f;
        var vel = _sparks.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.radial = new ParticleSystem.MinMaxCurve(-1.8f);
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(2.2f);

        _light = new GameObject("Light").AddComponent<Light>();
        _light.transform.SetParent(transform, false);
        _light.transform.localPosition = centre + Vector3.back * 1.2f;
        _light.type = LightType.Point;
        _light.color = Fire;
        _light.range = 14f;
        _light.shadows = LightShadows.None;
    }

    private ParticleSystem System(string name, Material m, ParticleSystemRenderSpace facing, float life, float rate)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = centre;
        go.transform.localRotation = Quaternion.identity;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.enabled = false;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.alignment = facing;
        ps.Play();
        return ps;
    }

    private void Update()
    {
        if (_light != null && !_going) _light.intensity = 6f + 2.5f * Mathf.Sin(Time.time * 2.1f) + Mathf.PerlinNoise(Time.time * 3f, 0f) * 2f;
    }

    /// <summary>The knight goes through: the gate flares, the screen twists into it, the run begins.</summary>
    public void Descend()
    {
        if (_going) return;
        _going = true;
        StartCoroutine(Flare());
    }

    private IEnumerator Flare()
    {
        MetaSounds.Play(MetaSounds.GateOpen, transform.position);
        if (GameplayInputGate.Instance != null) GameplayInputGate.Instance.SuspendWhileRunning(this);
        var em = _rings.emission;
        em.rateOverTime = 9f;
        var sem = _sparks.emission;
        sem.rateOverTime = 160f;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            _light.intensity = Mathf.Lerp(8f, 40f, t / 0.9f);
            _light.range = Mathf.Lerp(14f, 26f, t / 0.9f);
            yield return null;
        }
        PortalTwist.Play(MetaFlow.BeginRun, Fire);
    }
}
