using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Renders a small portrait of every foe in the Compendium's bestiary (posed from its idle clip, three-quarter view,
/// transparent background) to Assets/Resources/Meta/foe_&lt;Id&gt;.png. Tools > Lobby > Bake Bestiary Portraits.
/// An unseen foe shows the same picture tinted black: its silhouette.
/// </summary>
public static class BestiaryPortraits
{
    private const int Size = 112; // pixels; shown big, point-filtered, like the rest of the hub's pixel art

    private static readonly Dictionary<string, string> Prefabs = new Dictionary<string, string>
    {
        { "BasicEnemy", "Demon-Grunt" }, { "EliteEnemy", "Demon-Elite" }, { "EyeEnemy", "Eyeball-anims" },
        { "CasterEnemy", "Caster-anims" }, { "ShieldEnemy", "Shield-Skelly" }, { "SpinningEnemy", "Beyblade-anims" },
        { "BiterEnemy", "Biter-anims" }, { "DemonBoss", "Demon-Boss" }, { "HellLord", "HellLord-anims" }, { "InkShadow", "Ink-Shadow" },
        { "ArcherEnemy", "Skeleton-Archer" }, { "PriestEnemy", "Fallen-Priest" }, { "SummonerEnemy", "Pit-Summoner" },
    };

    /// <summary>Poses every foe now; renders them a couple of editor frames later, once their skinned meshes have
    /// caught up with the pose (they only update between frames).</summary>
    [MenuItem("Tools/Lobby/Bake Bestiary Portraits")]
    public static void Bake()
    {
        var posed = new List<(string id, GameObject go)>();
        int i = 0;
        foreach (var pair in Prefabs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Enemies/{pair.Value}.prefab");
            if (prefab == null) { Debug.LogWarning("[Bestiary] missing prefab " + pair.Value); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetPositionAndRotation(new Vector3(i++ * 40f, -2000f, 0f), Quaternion.identity);
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>()) ps.gameObject.SetActive(false);
            Pose(go);
            posed.Add((pair.Key, go));
        }
        int wait = 3;
        void Tick()
        {
            if (--wait > 0)
            {
                foreach (var p in posed) if (p.go != null) Pose(p.go); // keep the pose while the editor catches up
                EditorApplication.QueuePlayerLoopUpdate();
                EditorApplication.delayCall += Tick;
                return;
            }
            RenderAll(posed);
        }
        EditorApplication.QueuePlayerLoopUpdate();
        EditorApplication.delayCall += Tick;
    }

    private static List<(string id, GameObject go)> _posed;

    /// <summary>The two halves of <see cref="Bake"/>, for driving it a step at a time (the delayed calls only run
    /// while the editor has focus).</summary>
    public static void PoseOnly(params string[] only) // just these foes, when new ones are added: the rest keep their pictures
    {
        // Instances orphaned by a domain reload between the two halves would overlap (z-fight) the new ones.
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.parent == null && t.position.y < -1500f && !EditorUtility.IsPersistent(t)) Object.DestroyImmediate(t.gameObject);
        _posed = new List<(string id, GameObject go)>();
        int i = 0;
        foreach (var pair in Prefabs)
        {
            if (only.Length > 0 && System.Array.IndexOf(only, pair.Key) < 0) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Enemies/{pair.Value}.prefab");
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetPositionAndRotation(new Vector3(i++ * 40f, -2000f, 0f), Quaternion.identity);
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>()) ps.gameObject.SetActive(false);
            Pose(go);
            _posed.Add((pair.Key, go));
        }
        EditorApplication.QueuePlayerLoopUpdate();
    }

    public static void RenderPosed()
    {
        if (_posed != null) RenderAll(_posed);
        _posed = null;
    }

    private static void RenderAll(List<(string id, GameObject go)> posed)
    {
        var rig = new GameObject("__PortraitRig") { hideFlags = HideFlags.HideAndDontSave };
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.transform.SetParent(rig.transform);
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(1f, 0f, 1f, 0f); // magenta: nothing in hell is this colour, keyed out below
        cam.allowHDR = false;
        cam.fieldOfView = 26f;
        var key = new GameObject("Key").AddComponent<Light>();
        key.transform.SetParent(rig.transform);
        key.type = LightType.Directional;
        key.intensity = 2.2f;
        key.color = new Color(1f, 0.93f, 0.86f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.transform.SetParent(rig.transform);
        fill.type = LightType.Directional;
        fill.intensity = 0.9f;
        fill.color = new Color(0.7f, 0.6f, 0.9f);
        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.transform.SetParent(rig.transform);
        rim.type = LightType.Directional;
        rim.intensity = 1.4f;
        rim.color = new Color(1f, 0.45f, 0.3f);

        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        int made = 0;
        foreach (var (id, go) in posed)
        {
            if (go == null) continue;
            try
            {
                if (!Frame(go, out Bounds b)) continue;
                // Their dissolve shaders rest half-dissolved (spawn-in plays it to 0); portraits want them solid.
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    Material[] mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                        if (mats[m] != null && mats[m].HasProperty("_Dissolve"))
                        {
                            mats[m] = new Material(mats[m]) { hideFlags = HideFlags.DontSave };
                            mats[m].SetFloat("_Dissolve", -1f);
                            if (mats[m].HasProperty("_EdgeWidth")) mats[m].SetFloat("_EdgeWidth", 0f); // no cyan rim specks
                            if (mats[m].HasProperty("_EdgeColorIntensity")) mats[m].SetFloat("_EdgeColorIntensity", 0f);
                            if (mats[m].HasProperty("_EdgeColor")) mats[m].SetColor("_EdgeColor", Color.black);
                        }
                    r.sharedMaterials = mats;
                    r.SetPropertyBlock(null); // idle clips that animate _Dissolve leave it in a property block
                }
                fill.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(10f, 140f, 0f) * Vector3.forward);

                // Three-quarter view of its front (+z), a little from above; lights from the front-left and behind.
                Vector3 view = Quaternion.Euler(12f, id == "DemonBoss" ? 30f : 210f, 0f) * Vector3.forward; // the boss model faces -z
                float radius = b.extents.magnitude;
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                cam.transform.position = b.center - view * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = dist + radius * 3f;
                key.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(35f, 230f, 0f) * Vector3.forward);
                rim.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(20f, 30f, 0f) * Vector3.forward);

                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                // URP's final pass writes alpha 1 everywhere, so key out the clear colour (read back from a corner,
                // after whatever grading the pipeline applied).
                Color32[] px = tex.GetPixels32();
                Color32 bg = px[0];
                for (int p = 0; p < px.Length; p++)
                    if (Mathf.Abs(px[p].r - bg.r) + Mathf.Abs(px[p].g - bg.g) + Mathf.Abs(px[p].b - bg.b) < 12) px[p] = new Color32(0, 0, 0, 0);
                tex.SetPixels32(px);
                tex.Apply();
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"Assets/Resources/Meta/foe_{id}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                made++;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(rig);
        AssetDatabase.Refresh();
        MetaArtImport.Run();
        Debug.Log($"[Bestiary] baked {made} portraits");
    }

    // Its idle pose (or whatever its controller plays first), rather than a T-pose.
    private static void Pose(GameObject go)
    {
        Animator animator = go.GetComponentInChildren<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        if (clips.Length == 0) return;
        AnimationClip clip = System.Array.Find(clips, c => c.name.ToLower().Contains("idle")) ?? clips[0];
        PlayableGraph graph = PlayableGraph.Create();
        var output = AnimationPlayableOutput.Create(graph, "pose", animator);
        var playable = AnimationClipPlayable.Create(graph, clip);
        PlayableOutputExtensions.SetSourcePlayable(output, playable);
        graph.Play();
        PlayableExtensions.SetTime(playable, clip.length * 0.3f);
        graph.Evaluate(0f);
        graph.Destroy();
    }

    private static bool Frame(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            Bounds box = r.bounds;
            // A skinned mesh's own bounds can be far looser than the figure (they come from its import, not its pose),
            // which frames it small: measure it as it stands.
            if (r is SkinnedMeshRenderer skin && skin.sharedMesh != null)
            {
                var posed = new Mesh { hideFlags = HideFlags.DontSave };
                skin.BakeMesh(posed, true);
                Vector3[] points = posed.vertices;
                Matrix4x4 place = skin.transform.localToWorldMatrix;
                if (points.Length > 0)
                {
                    box = new Bounds(place.MultiplyPoint3x4(points[0]), Vector3.zero);
                    foreach (Vector3 point in points) box.Encapsulate(place.MultiplyPoint3x4(point));
                }
                Object.DestroyImmediate(posed);
            }
            if (!any) { b = box; any = true; }
            else b.Encapsulate(box);
        }
        return any;
    }
}
