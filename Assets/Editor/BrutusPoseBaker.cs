using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Keyframes Brutus's grabs on his own skeleton (Tools > Brutus > Bake Grabs), where his other charge clips were made on
/// another body and retargeted. Each clip is a handful of keys: where his hips and chest go, where each hand reaches, where
/// his feet stand. Every frame in between is posed on the Demon-Boss prefab (hands and feet by IK, so a planted foot
/// stays planted) and written out as a humanoid clip.
///
///  - GrabLeft (2.6 s): the left hand goes up and back, swings down and across (high left to low right), lifts whoever it
///    caught overhead and throws. GrabRight is the same, mirrored. The moments are in DemonBoss.Grapple and DemonBoss.Rush.
///  - RushSpin (1.78 s): out of the charge, both hands take the player; arms out, leaning back against the weight while the
///    script turns him a full circle; lets go and follows through.
///
/// Positions are metres from his feet: x to his right, y up, z forward. Angles are degrees.
/// </summary>
public static class BrutusPoseBaker
{
    private const string PrefabPath = "Assets/Prefabs/Enemies/Demon-Boss.prefab";
    private const string ControllerPath = "Assets/Animation/Enemy Animations/DemonBossEnemyAnim.controller";
    private const string Idle = "Assets/Animation/Human Animations/Animations/Male/Idles/HumanM@Idle01.fbx";
    private const string Folder = "Assets/Animation/Enemy Animations/Brutus";
    private const float Fps = 30f;

    // ---------------- A pose, as numbers
    public class Pose
    {
        public float T;
        public Vector3 Hips;                 // moved from where the idle has them
        public float Lean, Turn, Tilt;       // hips: forward, to the right, side to side
        public float ChestLean, ChestTurn;   // the chest, on top of the hips
        public float HeadDown;
        public Vector3 L, R;                 // the hands
        public float LFree = 1f, RFree = 1f; // 1 = the arm hangs as it does in the idle; 0 = the hand's at L / R
        public float LFist, RFist;           // 0 = open, 1 = shut
        public Vector3 LFoot, RFoot;         // moved from where the idle has them

        public Pose Mirror() => new Pose
        {
            T = T, Hips = Flip(Hips), Lean = Lean, Turn = -Turn, Tilt = -Tilt, ChestLean = ChestLean, ChestTurn = -ChestTurn,
            HeadDown = HeadDown, L = Flip(R), R = Flip(L), LFree = RFree, RFree = LFree, LFist = RFist, RFist = LFist,
            LFoot = Flip(RFoot), RFoot = Flip(LFoot),
        };

        private static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        public float[] ToArray() => new[]
        {
            Hips.x, Hips.y, Hips.z, Lean, Turn, Tilt, ChestLean, ChestTurn, HeadDown, L.x, L.y, L.z, R.x, R.y, R.z,
            LFree, RFree, LFist, RFist, LFoot.x, LFoot.y, LFoot.z, RFoot.x, RFoot.y, RFoot.z,
        };

        public static Pose From(float t, float[] a) => new Pose
        {
            T = t, Hips = new Vector3(a[0], a[1], a[2]), Lean = a[3], Turn = a[4], Tilt = a[5], ChestLean = a[6], ChestTurn = a[7],
            HeadDown = a[8], L = new Vector3(a[9], a[10], a[11]), R = new Vector3(a[12], a[13], a[14]), LFree = a[15], RFree = a[16],
            LFist = a[17], RFist = a[18], LFoot = new Vector3(a[19], a[20], a[21]), RFoot = new Vector3(a[22], a[23], a[24]),
        };
    }

    // ---------------- The clips
    private static readonly Vector3 Rest = new Vector3(-1.9f, 2.5f, 0.3f); // the left hand, hanging

    /// <summary>The left hand's grab. Keys closer together are faster.</summary>
    public static List<Pose> GrabLeft() => new List<Pose>
    {
        new Pose { T = 0f,    L = Rest, R = Mirrored(Rest) },
        // Up and back, the chest wound round after it, the weight on the back foot.
        new Pose { T = 0.34f, Hips = new Vector3(-0.15f, -0.25f, -0.25f), Lean = -8f, Turn = -22f, ChestLean = -8f, ChestTurn = -26f,
                   L = new Vector3(-2.2f, 5.6f, -0.7f), LFree = 0f, R = new Vector3(1.0f, 3.0f, 1.7f), RFree = 0f, LFist = 0.1f, RFist = 0.7f,
                   LFoot = new Vector3(-0.25f, 0f, -0.7f), RFoot = new Vector3(0.1f, 0f, 0.3f), HeadDown = 4f },
        new Pose { T = 0.52f, Hips = new Vector3(-0.2f, -0.35f, -0.35f), Lean = -11f, Turn = -26f, ChestLean = -10f, ChestTurn = -32f,
                   L = new Vector3(-2.3f, 5.75f, -1.0f), LFree = 0f, R = new Vector3(0.9f, 3.1f, 1.8f), RFree = 0f, LFist = 0f, RFist = 0.7f,
                   LFoot = new Vector3(-0.25f, 0f, -0.75f), RFoot = new Vector3(0.1f, 0f, 0.3f), HeadDown = 6f },
        // Swung down across in front of him, high on the left to low on the right, the left foot stepping in under it.
        new Pose { T = 0.6f,  Hips = new Vector3(-0.05f, -0.4f, 0.15f), Lean = 12f, Turn = -10f, ChestLean = 8f, ChestTurn = -16f,
                   L = new Vector3(-2.5f, 4.3f, 1.5f), LFree = 0f, R = new Vector3(1.6f, 2.8f, 0.6f), RFree = 0f, LFist = 0f, RFist = 0.8f,
                   LFoot = new Vector3(-0.2f, 0.35f, 0.1f), RFoot = new Vector3(0.1f, 0f, 0.1f), HeadDown = 0f },
        new Pose { T = 0.68f, Hips = new Vector3(0.1f, -0.75f, 0.55f), Lean = 30f, Turn = 12f, ChestLean = 18f, ChestTurn = 12f,
                   L = new Vector3(-1.1f, 2.3f, 2.9f), LFree = 0f, R = new Vector3(2.0f, 2.6f, -0.3f), RFree = 0f, LFist = 0f, RFist = 0.8f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -20f },
        new Pose { T = 0.76f, Hips = new Vector3(0.2f, -0.9f, 0.65f), Lean = 35f, Turn = 30f, ChestLean = 20f, ChestTurn = 32f,
                   L = new Vector3(0.9f, 1.5f, 2.8f), LFree = 0f, R = new Vector3(2.2f, 2.7f, -0.9f), RFree = 0f, LFist = 0.3f, RFist = 0.8f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -24f },
        new Pose { T = 0.86f, Hips = new Vector3(0.25f, -0.95f, 0.6f), Lean = 34f, Turn = 40f, ChestLean = 20f, ChestTurn = 42f,
                   L = new Vector3(2.2f, 1.3f, 1.9f), LFree = 0f, R = new Vector3(2.0f, 2.9f, -1.2f), RFree = 0f, LFist = 0.85f, RFist = 0.8f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -24f },
        // Up, the player in the fist, high overhead.
        new Pose { T = 1.08f, Hips = new Vector3(0.1f, -0.4f, 0.4f), Lean = 8f, Turn = 12f, ChestLean = 2f, ChestTurn = 10f,
                   L = new Vector3(0.1f, 4.0f, 2.4f), LFree = 0f, R = new Vector3(2.0f, 2.6f, 0.2f), RFree = 0f, LFist = 0.85f, RFist = 0.6f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -8f },
        new Pose { T = 1.26f, Hips = new Vector3(-0.05f, 0.05f, 0.3f), Lean = -7f, Turn = -12f, ChestLean = -10f, ChestTurn = -10f,
                   L = new Vector3(-1.35f, 6.1f, 0.6f), LFree = 0f, R = new Vector3(1.9f, 2.7f, 0.5f), RFree = 0f, LFist = 0.85f, RFist = 0.6f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -14f },
        // Held there a moment; then back...
        new Pose { T = 1.48f, Hips = new Vector3(-0.08f, 0f, 0.25f), Lean = -8f, Turn = -14f, ChestLean = -11f, ChestTurn = -12f,
                   L = new Vector3(-1.4f, 6.0f, 0.45f), LFree = 0f, R = new Vector3(1.7f, 3.0f, 0.9f), RFree = 0f, LFist = 0.9f, RFist = 0.7f,
                   LFoot = new Vector3(-0.15f, 0f, 1.0f), RFoot = new Vector3(0.15f, 0f, -0.15f), HeadDown = -14f },
        new Pose { T = 1.66f, Hips = new Vector3(-0.2f, -0.35f, -0.1f), Lean = -16f, Turn = -30f, ChestLean = -14f, ChestTurn = -32f,
                   L = new Vector3(-2.2f, 5.3f, -1.1f), LFree = 0f, R = new Vector3(0.9f, 3.6f, 1.9f), RFree = 0f, LFist = 0.9f, RFist = 0.7f,
                   LFoot = new Vector3(-0.2f, 0f, 0.2f), RFoot = new Vector3(0.2f, 0f, 0.3f), HeadDown = 2f },
        // ...and thrown, the whole body behind it.
        new Pose { T = 1.75f, Hips = new Vector3(0f, -0.35f, 0.45f), Lean = 8f, Turn = -4f, ChestLean = 4f, ChestTurn = -4f,
                   L = new Vector3(-1.7f, 5.2f, 1.3f), LFree = 0f, R = new Vector3(1.6f, 3.0f, 0.9f), RFree = 0f, LFist = 0.8f, RFist = 0.7f,
                   LFoot = new Vector3(-0.2f, 0.3f, 0.7f), RFoot = new Vector3(0.2f, 0f, 0.2f), HeadDown = -4f },
        new Pose { T = 1.83f, Hips = new Vector3(0.15f, -0.55f, 0.95f), Lean = 24f, Turn = 20f, ChestLean = 16f, ChestTurn = 22f,
                   L = new Vector3(-0.5f, 3.7f, 3.4f), LFree = 0f, R = new Vector3(2.2f, 2.8f, -0.5f), RFree = 0f, LFist = 0.1f, RFist = 0.7f,
                   LFoot = new Vector3(-0.15f, 0f, 1.35f), RFoot = new Vector3(0.2f, 0f, 0f), HeadDown = -14f },
        new Pose { T = 2.0f,  Hips = new Vector3(0.2f, -0.8f, 1.0f), Lean = 36f, Turn = 28f, ChestLean = 22f, ChestTurn = 26f,
                   L = new Vector3(0.6f, 1.6f, 2.4f), LFree = 0f, R = new Vector3(2.2f, 3.0f, -0.6f), RFree = 0f, LFist = 0.1f, RFist = 0.6f,
                   LFoot = new Vector3(-0.15f, 0f, 1.35f), RFoot = new Vector3(0.2f, 0f, 0f), HeadDown = -26f },
        new Pose { T = 2.3f,  Hips = new Vector3(0.05f, -0.3f, 0.5f), Lean = 14f, Turn = 8f, ChestLean = 8f, ChestTurn = 8f,
                   L = new Vector3(-1.2f, 2.2f, 1.2f), LFree = 0.4f, R = new Vector3(2.0f, 2.5f, 0f), RFree = 0.5f, LFist = 0.4f, RFist = 0.4f,
                   LFoot = new Vector3(-0.1f, 0.15f, 0.5f), RFoot = new Vector3(0.1f, 0f, 0f), HeadDown = -8f },
        new Pose { T = 2.6f,  L = Rest, R = Mirrored(Rest) },
    };

    public static List<Pose> RushSpin() => new List<Pose>
    {
        // Dug in: the charge stopped dead, arms coming round.
        new Pose { T = 0f,    Hips = new Vector3(0f, -0.6f, -0.35f), Lean = -10f, ChestLean = 6f,
                   L = new Vector3(-1.7f, 2.9f, 1.9f), R = new Vector3(1.7f, 2.9f, 1.9f), LFree = 0f, RFree = 0f,
                   LFoot = new Vector3(-0.3f, 0f, 0.6f), RFoot = new Vector3(0.3f, 0f, -0.4f), HeadDown = -6f },
        new Pose { T = 0.14f, Hips = new Vector3(0f, -0.7f, 0.2f), Lean = 18f, ChestLean = 14f,
                   L = new Vector3(-0.5f, 2.0f, 2.8f), R = new Vector3(0.5f, 2.0f, 2.8f), LFree = 0f, RFree = 0f, LFist = 0.6f, RFist = 0.6f,
                   LFoot = new Vector3(-0.3f, 0f, 0.6f), RFoot = new Vector3(0.3f, 0f, -0.4f), HeadDown = -18f },
        // The weight taken, wound up to the left.
        new Pose { T = 0.34f, Hips = new Vector3(0f, -0.85f, 0.1f), Lean = 8f, Turn = -24f, ChestLean = 4f, ChestTurn = -24f,
                   L = new Vector3(-1.5f, 2.2f, 2.1f), R = new Vector3(-0.6f, 2.2f, 2.4f), LFree = 0f, RFree = 0f, LFist = 1f, RFist = 1f,
                   LFoot = new Vector3(-0.4f, 0f, 0.2f), RFoot = new Vector3(0.4f, 0f, 0.1f), HeadDown = -10f },
        // Round: arms out straight, leaning back against it.
        new Pose { T = 0.44f, Hips = new Vector3(0f, -0.65f, -0.15f), Lean = -14f, ChestLean = -4f, ChestTurn = -4f,
                   L = new Vector3(-0.4f, 2.9f, 2.9f), R = new Vector3(0.4f, 2.9f, 2.9f), LFree = 0f, RFree = 0f, LFist = 1f, RFist = 1f,
                   LFoot = new Vector3(-0.45f, 0.35f, 0.3f), RFoot = new Vector3(0.45f, 0f, -0.1f), HeadDown = -10f },
        new Pose { T = 0.56f, Hips = new Vector3(0f, -0.7f, -0.35f), Lean = -20f, ChestLean = -7f,
                   L = new Vector3(-0.4f, 3.05f, 2.95f), R = new Vector3(0.4f, 3.05f, 2.95f), LFree = 0f, RFree = 0f, LFist = 1f, RFist = 1f,
                   LFoot = new Vector3(-0.45f, 0f, -0.1f), RFoot = new Vector3(0.45f, 0.35f, 0.3f), HeadDown = -10f },
        new Pose { T = 0.7f,  Hips = new Vector3(0f, -0.6f, -0.15f), Lean = -12f, ChestLean = -4f, ChestTurn = -10f,
                   L = new Vector3(-0.5f, 3.1f, 2.9f), R = new Vector3(0.3f, 3.1f, 2.95f), LFree = 0f, RFree = 0f, LFist = 1f, RFist = 1f,
                   LFoot = new Vector3(-0.4f, 0f, 0.5f), RFoot = new Vector3(0.45f, 0.15f, 0f), HeadDown = -8f },
        // Let go.
        new Pose { T = 0.75f, Hips = new Vector3(0f, -0.45f, 0.4f), Lean = 14f, Turn = 6f, ChestLean = 8f, ChestTurn = 10f,
                   L = new Vector3(-0.5f, 3.6f, 3.2f), R = new Vector3(0.7f, 3.6f, 3.1f), LFree = 0f, RFree = 0f, LFist = 0f, RFist = 0f,
                   LFoot = new Vector3(-0.35f, 0f, 1.0f), RFoot = new Vector3(0.4f, 0f, -0.2f), HeadDown = -8f },
        new Pose { T = 0.92f, Hips = new Vector3(0f, -0.75f, 0.7f), Lean = 30f, Turn = 18f, ChestLean = 16f, ChestTurn = 20f,
                   L = new Vector3(0.2f, 2.4f, 2.9f), R = new Vector3(2.1f, 2.4f, 1.5f), LFree = 0f, RFree = 0f, LFist = 0.1f, RFist = 0.1f,
                   LFoot = new Vector3(-0.35f, 0f, 1.0f), RFoot = new Vector3(0.4f, 0f, -0.2f), HeadDown = -20f },
        new Pose { T = 1.38f, Hips = new Vector3(0f, -0.3f, 0.3f), Lean = 12f, Turn = 4f, ChestLean = 6f, ChestTurn = 4f,
                   L = new Vector3(-1.5f, 2.3f, 0.9f), R = new Vector3(1.7f, 2.3f, 0.7f), LFree = 0.4f, RFree = 0.4f, LFist = 0.4f, RFist = 0.4f,
                   LFoot = new Vector3(-0.2f, 0.12f, 0.4f), RFoot = new Vector3(0.2f, 0f, -0.1f), HeadDown = -8f },
        new Pose { T = 1.78f, L = Rest, R = Mirrored(Rest) },
    };

    private static Vector3 Mirrored(Vector3 v) => new Vector3(-v.x, v.y, v.z);

    // ---------------- Baking
    [MenuItem("Tools/Brutus/Bake Grabs")]
    public static void Bake()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Animation/Enemy Animations", "Brutus");
        using (var rig = new Rig())
        {
            List<Pose> left = GrabLeft();
            Write(rig, "Brutus_GrabLeft", left);
            Write(rig, "Brutus_GrabRight", left.ConvertAll(p => p.Mirror()));
            Write(rig, "Brutus_RushSpin", RushSpin());
        }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        foreach (string name in new[] { "GrabLeft", "GrabRight", "RushSpin" }) AddState(controller, name);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
    }

    private static void AddState(AnimatorController controller, string name)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Folder}/Brutus_{name}.anim");
        AnimatorState idle = null;
        foreach (ChildAnimatorState s in machine.states)
        {
            if (s.state.name == "HumanM@Idle01") idle = s.state;
            if (s.state.name == name) { s.state.motion = clip; return; }
        }
        AnimatorState state = machine.AddState(name);
        state.motion = clip;
        if (idle == null) return;
        AnimatorStateTransition back = state.AddTransition(idle);
        back.hasExitTime = true;
        back.exitTime = 0.95f;
        back.duration = 0.15f;
    }

    private static void Write(Rig rig, string name, List<Pose> keys)
    {
        var frames = new List<(float, HumanPose)>();
        float length = keys[keys.Count - 1].T;
        for (float t = 0f; t < length + 0.001f; t += 1f / Fps) frames.Add((t, rig.Read(At(keys, t))));

        string path = $"{Folder}/{name}.anim";
        BowPoseBaker.Write(path, frames);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        // His body moves within the clip (steps, leans), not his place in the world.
        settings.loopBlendOrientation = settings.loopBlendPositionY = settings.loopBlendPositionXZ = true;
        settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            AnimationUtility.SetEditorCurve(clip, binding, Thin(AnimationUtility.GetEditorCurve(clip, binding)));
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
    }

    // Without the keys the ones either side of them already imply (the file was thirty times the size).
    private static AnimationCurve Thin(AnimationCurve curve)
    {
        Keyframe[] keys = curve.keys;
        var kept = new List<Keyframe> { keys[0] };
        int from = 0;
        for (int to = 2; to < keys.Length; to++)
        {
            bool straight = true;
            for (int i = from + 1; i < to && straight; i++)
            {
                float u = Mathf.InverseLerp(keys[from].time, keys[to].time, keys[i].time);
                straight = Mathf.Abs(Mathf.Lerp(keys[from].value, keys[to].value, u) - keys[i].value) < 0.004f;
            }
            if (straight) continue;
            from = to - 1;
            kept.Add(keys[from]);
        }
        kept.Add(keys[keys.Length - 1]);
        var thin = new AnimationCurve(kept.ToArray());
        for (int i = 0; i < thin.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(thin, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(thin, i, AnimationUtility.TangentMode.Linear);
        }
        return thin;
    }

    /// <summary>The keys at a moment: smooth through each one, never past it.</summary>
    public static Pose At(List<Pose> keys, float t)
    {
        int channels = keys[0].ToArray().Length;
        var values = new float[channels];
        for (int c = 0; c < channels; c++)
        {
            var curve = new AnimationCurve();
            foreach (Pose key in keys) curve.AddKey(key.T, key.ToArray()[c]);
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            values[c] = curve.Evaluate(t);
        }
        return Pose.From(t, values);
    }

    /// <summary>Brutus, put into poses. At the origin: a pose's body position is read in the world's space, and goes into the clip.</summary>
    public class Rig : System.IDisposable
    {
        public readonly GameObject Root;
        public readonly Animator Animator;
        private readonly HumanPoseHandler _handler;
        private readonly AnimationClip _idle;

        public Rig()
        {
            Root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            Root.hideFlags = HideFlags.HideAndDontSave;
            Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator = Root.GetComponentInChildren<Animator>();
            _handler = new HumanPoseHandler(Animator.avatar, Animator.transform);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Idle))
                if (o is AnimationClip c && !c.name.StartsWith("__")) _idle = c;
        }

        public void Dispose()
        {
            _handler.Dispose();
            Object.DestroyImmediate(Root);
        }

        private Transform Bone(HumanBodyBones b) => Animator.GetBoneTransform(b);
        private Vector3 World(Vector3 p) => Animator.transform.TransformPoint(p);

        private void SampleIdle()
        {
            PlayableGraph graph = PlayableGraph.Create();
            var output = AnimationPlayableOutput.Create(graph, "pose", Animator);
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, _idle);
            PlayableOutputExtensions.SetSourcePlayable(output, playable);
            graph.Play();
            PlayableExtensions.SetTime(playable, 0.0);
            graph.Evaluate(0f);
            graph.Destroy();
        }

        public void Set(Pose p)
        {
            SampleIdle();
            Transform body = Animator.transform, hips = Bone(HumanBodyBones.Hips);

            // Where the idle has the feet and hands, before anything moves.
            Transform lFoot = Bone(HumanBodyBones.LeftFoot), rFoot = Bone(HumanBodyBones.RightFoot);
            Vector3 lFootAt = lFoot.position + body.TransformVector(p.LFoot), rFootAt = rFoot.position + body.TransformVector(p.RFoot);
            Quaternion lFootTurn = lFoot.rotation, rFootTurn = rFoot.rotation;

            hips.position += body.TransformVector(p.Hips);
            hips.rotation = Quaternion.AngleAxis(p.Turn, Vector3.up) * Quaternion.AngleAxis(p.Lean, body.right)
                            * Quaternion.AngleAxis(p.Tilt, body.forward) * hips.rotation;
            foreach (HumanBodyBones b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                Transform bone = Bone(b);
                bone.rotation = Quaternion.AngleAxis(p.ChestTurn / 3f, Vector3.up) * Quaternion.AngleAxis(p.ChestLean / 3f, body.right) * bone.rotation;
            }
            Transform neck = Bone(HumanBodyBones.Neck);
            // Faces where he's facing, not where his chest has gone.
            neck.rotation = Quaternion.AngleAxis(-(p.Turn + p.ChestTurn) * 0.7f, Vector3.up) * Quaternion.AngleAxis(p.HeadDown, body.right) * neck.rotation;

            Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, lFoot, lFootAt, lFootTurn, -0.35f);
            Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, rFoot, rFootAt, rFootTurn, 0.35f);

            Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, World(p.L), p.LFree, -1f);
            Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, World(p.R), p.RFree, 1f);
        }

        private void Leg(HumanBodyBones thigh, HumanBodyBones shin, Transform foot, Vector3 at, Quaternion turn, float out_)
        {
            Transform t = Bone(thigh);
            Vector3 knee = (t.position + at) * 0.5f + Animator.transform.forward * 2f + Animator.transform.right * out_;
            BowPoseBaker.Solve(t, Bone(shin), foot, at, knee);
            foot.rotation = turn;
        }

        private void Arm(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 at, float free, float side)
        {
            Transform u = Bone(upper), l = Bone(lower), h = Bone(hand);
            Quaternion u0 = u.rotation, l0 = l.rotation;
            // The elbow out to the side and a little behind, or under a raised hand.
            Vector3 elbow = (u.position + at) * 0.5f + Animator.transform.right * (side * 1.2f) - Animator.transform.forward * 0.5f - Vector3.up * 0.4f;
            BowPoseBaker.Solve(u, l, h, at, elbow);
            if (free <= 0f) return;
            Quaternion u1 = u.rotation, l1 = l.rotation;
            u.rotation = Quaternion.Slerp(u1, u0, free);
            l.rotation = Quaternion.Slerp(l1, l0, free);
        }

        public HumanPose Read(Pose p)
        {
            Set(p);
            var pose = new HumanPose();
            _handler.GetHumanPose(ref pose);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                if (!muscle.EndsWith("Stretched")) continue;
                pose.muscles[i] = Mathf.Lerp(0.7f, -0.8f, muscle.StartsWith("Left") ? p.LFist : p.RFist);
            }
            return pose;
        }
    }
}
