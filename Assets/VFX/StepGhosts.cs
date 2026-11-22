using System.Collections;
using UnityEngine;

/// <summary>The Swift gauntlet's quick step: the knight's shape left hanging behind him a few times over, fading.</summary>
public class StepGhosts : MonoBehaviour
{
    private const int Count = 4;
    private const float FadeSeconds = 0.28f;
    private static readonly Color Tint = new Color(1f, 0.22f, 0.38f, 0.14f);

    private static Material _material;

    public static void Play(MonoBehaviour player, float seconds)
    {
        if (_material == null)
        {
            Material additive = Resources.Load<Material>("GemFx/AuraAdditive");
            if (additive == null) return;
            _material = new Material(additive);
        }
        player.StartCoroutine(Leave(player.transform, seconds));
    }

    private static IEnumerator Leave(Transform player, float seconds)
    {
        for (int i = 0; i < Count; i++)
        {
            foreach (SkinnedMeshRenderer skin in player.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.enabled && skin.gameObject.activeInHierarchy) Ghost(skin);
            for (float t = 0f; t < seconds / Count; t += PlayerClock.deltaTime) yield return null;
        }
    }

    private static void Ghost(SkinnedMeshRenderer skin)
    {
        var mesh = new Mesh();
        skin.BakeMesh(mesh, true);
        var go = new GameObject("Step Ghost", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        go.transform.localScale = skin.transform.lossyScale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        var view = go.GetComponent<MeshRenderer>();
        var materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++) materials[i] = _material;
        view.sharedMaterials = materials;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        go.AddComponent<StepGhosts>().StartCoroutine(Fade(go, view, mesh));
    }

    private static IEnumerator Fade(GameObject go, MeshRenderer view, Mesh mesh)
    {
        var block = new MaterialPropertyBlock();
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            Color colour = Tint;
            colour.a *= 1f - t / FadeSeconds;
            block.SetColor("_Color", colour);
            block.SetColor("_BaseColor", colour);
            block.SetColor("_TintColor", colour);
            view.SetPropertyBlock(block);
            yield return null;
        }
        Destroy(mesh);
        Destroy(go);
    }
}
