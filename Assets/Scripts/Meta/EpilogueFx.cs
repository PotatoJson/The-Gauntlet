using System.Collections;
using UnityEngine;

/// <summary>
/// The Epilogue page striking out a death: time catches for a beat, a ring of burning pages whirls up round the knight,
/// a gold flash, and the banner says what happened.
/// </summary>
public class EpilogueFx : MonoBehaviour
{
    public static void Play(Transform knight)
    {
        var go = new GameObject("Epilogue");
        go.transform.position = knight.position;
        go.AddComponent<EpilogueFx>().StartCoroutine(go.GetComponent<EpilogueFx>().Run(knight));
        MetaBanner.Show(MetaCatalog.Icon("page_epilogue"), MetaUi.L("Meta_epilogue_Name"), MetaUi.L("Meta_Revived"), MetaUi.Gold);
    }

    private IEnumerator Run(Transform knight)
    {
        MetaSounds.Play(MetaSounds.Revive, knight.position);

        // Pages: stretched quads of warm light spiralling up and out.
        var ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
        main.startRotation3D = false;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.7f), new Color(1f, 0.55f, 0.2f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.useUnscaledTime = true;
        var emission = ps.emission;
        emission.enabled = false;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.orbitalY = new ParticleSystem.MinMaxCurve(5f);
        vel.radial = new ParticleSystem.MinMaxCurve(1.2f);
        vel.y = new ParticleSystem.MinMaxCurve(2.5f);
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("ChargePulse/ChargePulse_Glow");

        for (int i = 0; i < 50; i++)
        {
            float a = i / 50f * Mathf.PI * 2f;
            ps.Emit(new ParticleSystem.EmitParams { position = knight.position + new Vector3(Mathf.Cos(a), Random.Range(0f, 1.6f), Mathf.Sin(a)) * 1.1f }, 1);
        }

        var light = gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.8f, 0.45f);
        light.range = 8f;

        // A beat of near-stillness, then time comes back.
        float prior = Time.timeScale;
        Time.timeScale = 0.15f;
        for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime)
        {
            light.intensity = 9f * (1f - t / 1.6f);
            if (t > 0.45f && Time.timeScale < prior) Time.timeScale = Mathf.MoveTowards(Time.timeScale, prior, Time.unscaledDeltaTime * 2f);
            transform.position = knight != null ? knight.position : transform.position;
            yield return null;
        }
        Time.timeScale = prior;
        Destroy(gameObject, 1.5f);
    }
}
