using UnityEngine;

/// <summary>
/// The Library's air: embers rising off the lava below, ash and the odd loose page drifting down, all round the floor.
/// </summary>
public class LobbyAmbience : MonoBehaviour
{
    public float radius = 16f;

    private void Start()
    {
        Material glow = Resources.Load<Material>("ChargePulse/ChargePulse_Glow");
        Material dot = Resources.Load<Material>("ChargePulse/ChargePulse_Dot");

        ParticleSystem embers = Make("Embers", dot, new Vector3(0, -3f, 0), 40f, 7f);
        var em = embers.main;
        em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.35f, 0.08f), new Color(1f, 0.7f, 0.25f));
        em.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        em.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
        var ev = embers.velocityOverLifetime;
        ev.enabled = true;
        ev.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        ev.y = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        ev.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var noise = embers.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.4f;

        ParticleSystem ash = Make("Ash", dot, new Vector3(0, 14f, 0), 25f, 12f);
        var am = ash.main;
        am.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.3f, 0.3f), new Color(0.6f, 0.5f, 0.45f));
        am.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        am.startSpeed = 0f;
        am.gravityModifier = 0.02f;
        var an = ash.noise;
        an.enabled = true;
        an.strength = 0.4f;

        ParticleSystem pages = Make("Pages", glow, new Vector3(0, 12f, 0), 2.5f, 14f);
        var pm = pages.main;
        pm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.6f, 0.9f), new Color(1f, 0.6f, 0.3f, 0.9f));
        pm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.3f);
        pm.startSpeed = 0f;
        pm.gravityModifier = 0.03f;
        pm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var pr = pages.rotationOverLifetime;
        pr.enabled = true;
        pr.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
        var pn = pages.noise;
        pn.enabled = true;
        pn.strength = 0.8f;
        pn.frequency = 0.2f;
    }

    private ParticleSystem Make(string name, Material m, Vector3 at, float rate, float life)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = life;
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.prewarm = true;
        var em = ps.emission;
        em.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        ps.Play();
        return ps;
    }
}
