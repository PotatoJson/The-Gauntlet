using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The regular enemies' own effects (their tells, swings, stuns and deaths): prefabs in Resources/EnemyFx, named Foe_*,
/// built by the editor's GauntletFxBuilder. Played by name so no enemy prefab or level needs each one dragged in.
/// </summary>
public static class FoeFx
{
    private static readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();

    /// <summary>Plays one there (nothing happens if it hasn't been built). Under <paramref name="on"/>, it keeps its own
    /// size whatever that is scaled to.</summary>
    public static GameObject Play(string name, Vector3 at, Quaternion facing, Transform on = null, float scale = 1f)
    {
        if (!_prefabs.TryGetValue(name, out GameObject prefab))
            _prefabs[name] = prefab = Resources.Load<GameObject>("EnemyFx/" + name);
        if (prefab == null) return null;

        GameObject fx = Object.Instantiate(prefab, at, facing, on);
        float parent = on != null ? Mathf.Max(0.01f, on.lossyScale.x) : 1f;
        fx.transform.localScale = prefab.transform.localScale * (scale / parent);
        return fx;
    }

    public static GameObject Play(string name, Vector3 at, Transform on = null, float scale = 1f) => Play(name, at, Quaternion.identity, on, scale);

    /// <summary>A looping one that's done: let go of, and left to die down.</summary>
    public static void Fade(GameObject fx)
    {
        if (fx == null) return;
        fx.transform.SetParent(null);
        foreach (ParticleSystem system in fx.GetComponentsInChildren<ParticleSystem>()) system.Stop();
        Object.Destroy(fx, 1.5f);
    }
}
