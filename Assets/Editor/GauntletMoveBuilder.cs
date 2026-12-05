using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The gauntlet styles' own moves (Tools > Gauntlet FX > Build Moves): the Comet's dash and the Tether's aim and throw,
/// each cut out of a clip in the animation library nothing else uses, with no events (PlayerCombat times them itself) and
/// no root motion (it moves him itself). Puts them on the player's animator, a mirrored state for the left hand.
/// </summary>
public static class GauntletMoveBuilder
{
    private const string ControllerPath = "Assets/Animation/PlayerAnimator.controller";
    private const string Library = "Assets/Models/UAL2.fbx";
    private const string Folder = "Assets/Animation/Gauntlets/";

    [MenuItem("Tools/Gauntlet FX/Build Moves")]
    public static void Build()
    {
        System.IO.Directory.CreateDirectory(Folder);
        // The library's sword dash: the wind-up skipped, the lunge and its held reach, a short way back.
        AnimationClip dash = Bake("Sword_Dash_RM", "Comet_Dash", 0.5f, false, (0f, 0.2f), (0.06f, 0.33f), (0.2f, 0.55f), (0.34f, 0.9f), (0.5f, 1.35f));
        // The arm held back, to aim.
        AnimationClip aim = Poses("Tether_Aim", 1f, (0f, "Idle_Loop", 0f, "back"), (0.5f, "Idle_Loop", 0.5f, "back"), (1f, "Idle_Loop", 1f, "back"));
        // Standing: the arm drawn back, wound a little further, thrust straight out (as the chain leaves), and kept there while it flies.
        AnimationClip thrown = Poses("Tether_Throw", 1.3f, (0f, "Idle_Loop", 0f, "back"), (0.08f, "Idle_Loop", 0f, "wound"), (0.2f, "Idle_Loop", 0f, "out"), (1.05f, "Idle_Loop", 0f, "out"), (1.3f, "Idle_Loop", 0f, ""));
        // The yank: from held out, hauled right back to where the throw began, and down.
        AnimationClip pulled = Poses("Tether_Pull", 0.75f, (0f, "Idle_Loop", 0f, "out"), (0.06f, "Idle_Loop", 0f, "out"), (0.22f, "Idle_Loop", 0f, "wound"), (0.45f, "Idle_Loop", 0f, "back"), (0.75f, "Idle_Loop", 0f, ""));

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorStateMachine body = layers[0].stateMachine;
        AnimatorStateMachine cast = System.Array.Find(layers, l => l.name == "Cast").stateMachine;
        foreach (bool right in new[] { true, false })
        {
            string side = right ? "_R" : "_L";
            State(body, "Comet_Dash" + side, dash, !right, body.defaultState, 0.9f);
            // The chain's are the arm's alone (the Cast layer): his legs are his own while it's out.
            Remove(body, "Tether_Throw" + side);
            Remove(body, "Tether_Pull" + side);
            State(cast, "Tether_Throw" + side, thrown, !right, null, 0f);
            State(cast, "Tether_Pull" + side, pulled, !right, null, 0f);
            State(cast, "Tether_Aim" + side, aim, !right, null, 0f);
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Gauntlet moves built");
    }

    private static void Remove(AnimatorStateMachine machine, string name)
    {
        foreach (ChildAnimatorState child in machine.states) if (child.state.name == name) { machine.RemoveState(child.state); return; }
    }

    private static void State(AnimatorStateMachine machine, string name, AnimationClip clip, bool mirror, AnimatorState after, float exit)
    {
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states) if (child.state.name == name) state = child.state;
        if (state == null)
        {
            state = machine.AddState(name);
            if (after != null)
            {
                AnimatorStateTransition back = state.AddTransition(after);
                back.hasExitTime = true;
                back.exitTime = exit;
                back.hasFixedDuration = true;
                back.duration = 0.12f;
            }
        }
        state.motion = clip;
        state.mirror = mirror;
        state.writeDefaultValues = true;
    }

    /// <summary>A clip of the library's, retimed: at each moment of the new clip, the moment of the old one it shows.</summary>
    private static AnimationClip Bake(string source, string name, float length, bool loop, params (float at, float from)[] remap)
    {
        AnimationClip from = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Library))
            if (o is AnimationClip c && c.name == "Armature|" + source) from = c;
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves();

        var time = new AnimationCurve();
        foreach ((float at, float t) in remap) time.AddKey(new Keyframe(at, t));
        for (int i = 0; i < time.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(time, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(time, i, AnimationUtility.TangentMode.ClampedAuto);
        }

        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(from))
        {
            string property = binding.propertyName;
            if (property.StartsWith("LeftHandT") || property.StartsWith("LeftHandQ") || property.StartsWith("RightHandT") || property.StartsWith("RightHandQ")) continue;
            AnimationCurve was = AnimationUtility.GetEditorCurve(from, binding);
            bool travel = property == "RootT.x" || property == "RootT.z"; // where it goes is PlayerCombat's to say
            var curve = new AnimationCurve();
            for (float t = 0f; t <= length + 0.001f; t += 1f / 30f)
                curve.AddKey(t, was.Evaluate(travel ? 0f : Mathf.Clamp(time.Evaluate(t), 0f, from.length)));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(from); // the way it faces
        settings.startTime = 0f;
        settings.stopTime = length;
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimationClip Find(string source)
    {
        foreach (string library in new[] { Library, "Assets/Models/UAL1.fbx" })
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(library))
                if (o is AnimationClip c && c.name == "Armature|" + source) return c;
        return null;
    }

    /// <summary>A clip that goes from one pose to the next, each a moment of some clip in the library, eased between.</summary>
    private static AnimationClip Poses(string name, float length, params (float at, string clip, float from, string arm)[] keys)
    {
        var sources = new AnimationClip[keys.Length];
        for (int i = 0; i < keys.Length; i++) sources[i] = Find(keys[i].clip);
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves();

        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(sources[0]))
        {
            string property = binding.propertyName;
            if (property.StartsWith("LeftHandT") || property.StartsWith("LeftHandQ") || property.StartsWith("RightHandT") || property.StartsWith("RightHandQ")) continue;
            bool travel = property == "RootT.x" || property == "RootT.z";
            var values = new float[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                // The throwing arm (the right: the left hand's state is mirrored) is posed by its muscles, found by trying them on the rig.
                bool arm = property.StartsWith("Right Shoulder") || property.StartsWith("Right Arm") || property.StartsWith("Right Forearm") || property.StartsWith("Right Hand") || property.StartsWith("RightHand.");
                AnimationCurve was = AnimationUtility.GetEditorCurve(sources[i], binding) ?? AnimationUtility.GetEditorCurve(sources[0], binding);
                if (arm && Arm(keys[i].arm, property, out float posed)) { values[i] = posed; continue; }
                values[i] = was.Evaluate(travel ? 0f : keys[i].from);
            }
            var curve = new AnimationCurve();
            for (float t = 0f; t <= length + 0.001f; t += 1f / 30f)
            {
                int i = 0;
                while (i < keys.Length - 2 && t > keys[i + 1].at) i++;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[i].at, keys[i + 1].at, t));
                curve.AddKey(t, travel ? values[0] : Mathf.Lerp(values[i], values[i + 1], u));
            }
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(sources[0]);
        settings.startTime = 0f;
        settings.stopTime = length;
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    // The throwing arm's poses, as (Arm Down-Up, Arm Front-Back, Forearm Stretch, Arm Twist): drawn back with the fist out to
    // the side of the chest (this knight's gauntlets are thick: any nearer and it's inside him);
    // wound back a little further and higher; and straight out to the front at the shoulder's height.
    private static bool Arm(string pose, string property, out float value)
    {
        value = 0f;
        (float up, float front, float stretch, float twist) = pose == "back" ? (-0.3f, 0.375f, -0.5f, 0.5f) : pose == "wound" ? (-0.15f, 0.6f, -0.6f, 0.5f)
            : pose == "out" ? (0.3f, -0.875f, 1f, 1f) : (0f, 0f, 0f, 0f);
        if (pose == "") return false; // as the body's clip has it
        switch (property)
        {
            case "Right Arm Down-Up": value = up; return true;
            case "Right Arm Front-Back": value = front; return true;
            case "Right Forearm Stretch": value = stretch; return true;
            case "Right Arm Twist In-Out": value = twist; return true;
            default: return false;
        }
    }
}
