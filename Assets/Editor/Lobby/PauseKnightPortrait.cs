using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// The pause menu's cut-in: the knight, mid-blow, rendered from below and cut down to three tones (black, blood red,
/// bone) with an ember rim, to Assets/Resources/Meta/pause_knight.png. Two steps, because a skinned mesh only follows
/// a pose on the next editor frame: <see cref="Pose"/>, then <see cref="Render"/>.
/// </summary>
public static class PauseKnightPortrait
{
    private const int W = 180, H = 270;
    private static readonly List<(string name, GameObject go)> Posed = new List<(string, GameObject)>();

    private static readonly Color Black = new Color32(12, 7, 16, 255);
    private static readonly Color Red = new Color32(160, 28, 28, 255);
    private static readonly Color Bone = new Color32(244, 228, 188, 255);
    private static readonly Color Ember = new Color32(255, 122, 58, 255);

    /// <summary>Poses one knight per (clip, time) so they can be compared; each is saved as pause_knight_&lt;clip&gt;.</summary>
    public static void Pose(params (string clip, float t)[] poses)
    {
        Clear();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        // One sampling pass for them all: each new pass puts back whatever the last one moved.
        if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();
        for (int i = 0; i < poses.Length; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetPositionAndRotation(new Vector3(i * 30f, -3000f, 0f), Quaternion.identity);
            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true)) c.gameObject.SetActive(false);
            Animator animator = go.GetComponentInChildren<Animator>();
            animator.fireEvents = false; // sampling a blow would swing the real hitbox code
            AnimationClip clip = System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == poses[i].clip);
            // The editor's own clip sampling (what the Animation window uses): a humanoid clip lands on the rig
            // properly, and holds until Render stops the animation mode.
            if (clip != null) AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * poses[i].t);
            Posed.Add((poses[i].clip, go));
        }
        AnimationMode.EndSampling();
        EditorApplication.QueuePlayerLoopUpdate();
    }

    /// <summary>Renders what <see cref="Pose"/> set up. With <paramref name="final"/>, the first one becomes pause_knight.</summary>
    public static void Render(string final = null)
    {
        var rig = new GameObject("__KnightRig") { hideFlags = HideFlags.HideAndDontSave };
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.transform.SetParent(rig.transform);
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(1f, 0f, 1f, 1f);
        cam.fieldOfView = 24f;
        var key = new GameObject("Key").AddComponent<Light>();
        key.transform.SetParent(rig.transform);
        key.type = LightType.Directional;
        key.intensity = 2.4f;
        var rim = new GameObject("Rim").AddComponent<Light>();
        rim.transform.SetParent(rig.transform);
        rim.type = LightType.Directional;
        rim.intensity = 1.6f;

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        foreach (var (name, go) in Posed)
        {
            if (go == null) continue;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) continue;

            // From low and to the front-left: a hero shot.
            Vector3 view = Quaternion.Euler(-8f, 155f, 0f) * Vector3.forward;
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.98f;
            cam.transform.position = b.center - view * dist + Vector3.down * 0.15f;
            cam.transform.LookAt(b.center);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = dist * 3f;
            key.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(30f, 120f, 0f) * Vector3.forward);
            rim.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(10f, -30f, 0f) * Vector3.forward);

            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            Posterize(tex);
            string file = final != null ? "pause_knight" : "pause_knight_" + name.Replace("|", "_");
            System.IO.File.WriteAllBytes($"Assets/Resources/Meta/{file}.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            if (final != null) break;
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(rig);
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        Clear();
        AssetDatabase.Refresh();
    }

    // Three tones by brightness (the background keyed out), then an ember rim round the silhouette.
    private static void Posterize(Texture2D tex)
    {
        Color32[] px = tex.GetPixels32();
        Color32 bg = px[0];
        var solid = new bool[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) + Mathf.Abs(c.b - bg.b) < 40) { px[i] = new Color32(0, 0, 0, 0); continue; }
            solid[i] = true;
            float lum = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;
            px[i] = lum > 0.55f ? Bone : lum > 0.22f ? Red : Black;
        }
        var outlined = (Color32[])px.Clone();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (solid[i]) continue;
                bool edge = (x > 0 && solid[i - 1]) || (x < W - 1 && solid[i + 1]) || (y > 0 && solid[i - W]) || (y < H - 1 && solid[i + W]);
                if (edge) outlined[i] = Ember;
            }
        tex.SetPixels32(outlined);
        tex.Apply();
    }

    private static void Clear()
    {
        foreach (var (_, go) in Posed) if (go != null) Object.DestroyImmediate(go);
        Posed.Clear();
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            if (t != null && t.parent == null && t.position.y < -2500f && !EditorUtility.IsPersistent(t)) Object.DestroyImmediate(t.gameObject);
    }
}
