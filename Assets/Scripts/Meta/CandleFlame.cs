using UnityEngine;

/// <summary>A candle's flame: a small flickering glow and a warm light.</summary>
public class CandleFlame : MonoBehaviour
{
    public float lightRange = 4f;
    public float lightIntensity = 2.2f;
    private Light _light;
    private float _seed;

    private void Start()
    {
        _seed = Random.value * 100f;
        var ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.4f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 30;
        var em = ps.emission;
        em.rateOverTime = 22f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 4f;
        shape.radius = 0.01f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0f)));
        GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("ChargePulse/ChargePulse_Glow");
        ps.Play();

        _light = gameObject.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = new Color(1f, 0.6f, 0.25f);
        _light.range = lightRange;
        _light.shadows = LightShadows.None;
    }

    private void Update()
    {
        float n = Mathf.PerlinNoise(Time.time * 6f, _seed);
        _light.intensity = lightIntensity * (0.75f + 0.45f * n);
    }
}
