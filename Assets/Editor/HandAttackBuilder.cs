using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The attacks that let each button be a hand (Tools > Player > Build Hand Attacks): the mirrored running and jump attacks,
/// and the Twin Strike, made out of a swing in the animation library. Puts them on the player's animator, makes their
/// attack nodes and gives those to the player's prefab.
/// </summary>
public static class HandAttackBuilder
{
    private const string ControllerPath = "Assets/Animation/PlayerAnimator.controller";
    private const string NodeFolder = "Assets/ScriptableObjects/AttackNodes/";
    private const string PrefabPath = "Assets/Prefabs/Player.prefab";
    private const string ClipPath = "Assets/Animation/TwinStrike.anim";

    [MenuItem("Tools/Player/Build Hand Attacks")]
    public static void Build()
    {
        Bake();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        Mirror(controller, machine, "RunningLight", "RunningLightR");
        Mirror(controller, machine, "RunningHeavy", "RunningHeavyR");
        Mirror(controller, machine, "JumpAttack", "JumpAttackL");
        AddTwin(controller, machine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);

        AttackNode runLight = Node("RunningLight", "RunningLightR", StrikeHand.Right);
        AttackNode runHeavy = Node("RunningHeavy", "RunningHeavyR", StrikeHand.Right);
        AttackNode jump = Node("JumpAttack", "JumpAttackL", StrikeHand.Left);
        AttackNode twin = Node("Light1", "TwinStrike", StrikeHand.Both);
        twin.StaminaCost = 18;
        twin.DamageMult = 1f; // each fist
        twin.LungeForce = 14f;
        twin.NextLightAttack = twin.NextHeavyAttack = null;
        EditorUtility.SetDirty(twin);
        AssetDatabase.SaveAssetIfDirty(twin);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        var combat = root.GetComponent<PlayerCombat>();
        combat.RunningLightRight = runLight;
        combat.RunningHeavyRight = runHeavy;
        combat.JumpAttackLeft = jump;
        combat.TwinStrike = twin;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static AttackNode Node(string like, string name, StrikeHand hand)
    {
        AttackNode from = null;
        foreach (string guid in AssetDatabase.FindAssets("t:AttackNode"))
        {
            var node = AssetDatabase.LoadAssetAtPath<AttackNode>(AssetDatabase.GUIDToAssetPath(guid));
            if (node.AnimationTrigger == like) from = node;
        }
        string path = NodeFolder + name + ".asset";
        var made = AssetDatabase.LoadAssetAtPath<AttackNode>(path);
        if (made == null)
        {
            made = Object.Instantiate(from);
            AssetDatabase.CreateAsset(made, path);
        }
        made.AnimationTrigger = name;
        made.StrikingHand = hand;
        EditorUtility.SetDirty(made);
        AssetDatabase.SaveAssetIfDirty(made);
        return made;
    }

    // ---------------- The animator

    private static AnimatorStateTransition From(AnimatorStateMachine machine, string trigger) =>
        System.Array.Find(machine.anyStateTransitions, t => t.conditions.Length > 0 && t.conditions[0].parameter == trigger);

    private static AnimatorStateMachine OwnerOf(AnimatorStateMachine machine, AnimatorState state)
    {
        if (System.Array.Exists(machine.states, s => s.state == state)) return machine;
        foreach (ChildAnimatorStateMachine child in machine.stateMachines)
        {
            AnimatorStateMachine found = OwnerOf(child.stateMachine, state);
            if (found != null) return found;
        }
        return null;
    }

    private static AnimatorState Add(AnimatorController controller, AnimatorStateMachine machine, AnimatorState like, string name)
    {
        AnimatorStateMachine owner = OwnerOf(machine, like);
        Vector3 at = System.Array.Find(owner.states, s => s.state == like).position + new Vector3(0f, 60f, 0f);
        AnimatorState state = owner.AddState(name, at);
        state.writeDefaultValues = like.writeDefaultValues;
        state.speed = like.speed;
        state.speedParameterActive = like.speedParameterActive;
        state.speedParameter = like.speedParameter;
        state.motion = like.motion;
        foreach (AnimatorStateTransition t in like.transitions)
            Copy(t, t.isExit ? state.AddExitTransition() : t.destinationStateMachine != null ? state.AddTransition(t.destinationStateMachine) : state.AddTransition(t.destinationState));
        if (!System.Array.Exists(controller.parameters, p => p.name == name)) controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        return state;
    }

    private static void Copy(AnimatorStateTransition from, AnimatorStateTransition to)
    {
        to.hasExitTime = from.hasExitTime;
        to.exitTime = from.exitTime;
        to.duration = from.duration;
        to.hasFixedDuration = from.hasFixedDuration;
        to.offset = from.offset;
        to.canTransitionToSelf = from.canTransitionToSelf;
        to.interruptionSource = from.interruptionSource;
        to.orderedInterruption = from.orderedInterruption;
        foreach (AnimatorCondition c in from.conditions) to.AddCondition(c.mode, c.threshold, c.parameter);
    }

    private static void Mirror(AnimatorController controller, AnimatorStateMachine machine, string trigger, string name)
    {
        if (From(machine, name) != null) return;
        AnimatorStateTransition any = From(machine, trigger);
        AnimatorState state = Add(controller, machine, any.destinationState, name);
        state.mirror = true;
        AnimatorStateTransition to = machine.AddAnyStateTransition(state);
        Copy(any, to);
        to.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = name } };
    }

    private static void AddTwin(AnimatorController controller, AnimatorStateMachine machine)
    {
        AnimatorStateTransition any = From(machine, "TwinStrike");
        if (any == null)
        {
            AnimatorState state = Add(controller, machine, From(machine, "SwiftJab").destinationState, "TwinStrike");
            any = machine.AddAnyStateTransition(state);
            Copy(From(machine, "SwiftJab"), any);
            any.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "TwinStrike" } };
        }
        any.canTransitionToSelf = true;
        any.duration = 0.07f;
        AnimatorState twin = any.destinationState;
        twin.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        twin.speedParameterActive = false;
        twin.speed = 1f;
        foreach (AnimatorStateTransition t in twin.transitions) // back to standing, at its end
        {
            t.hasExitTime = true;
            t.exitTime = 0.92f;
            t.duration = 0.12f;
        }
    }

    // ---------------- The Twin Strike: the library's pickaxe swing, with the left arm doing as the right does, so both fists go
    // up over the head and come down together.

    private const string Library = "Assets/Models/UAL2.fbx", Swing = "Armature|Mining_Loop";
    private const float Length = 0.86f;

    // When in the swing each moment comes from: it loops, so its end's the fists coming up.
    private static readonly (float at, float from)[] Remap =
    {
        (0f, 0.62f), (0.15f, 0.88f), (0.2f, 0.9f), (0.31f, 1.06f), (0.36f, 1.1f), (0.5f, 1.2f), (Length, 1.42f),
    };
    private const float Turn = 0.25f; // how much of the swing's turning of the trunk is kept: both arms are to the front

    private const float Inward = 0.32f, Lift = 0.5f; // the fists brought together as they land, the arms out straight and to the front (a punch's reach)

    private static void Bake()
    {
        AnimationClip swing = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Library))
            if (o is AnimationClip c && c.name == Swing) swing = c;
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.ClearCurves();

        var time = new AnimationCurve();
        foreach ((float at, float from) in Remap) time.AddKey(new Keyframe(at, from));
        for (int i = 0; i < time.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(time, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(time, i, AnimationUtility.TangentMode.ClampedAuto);
        }

        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(swing))
        {
            string name = binding.propertyName;
            if (name.StartsWith("LeftHandT") || name.StartsWith("LeftHandQ") || name.StartsWith("RightHandT") || name.StartsWith("RightHandQ")) continue;
            EditorCurveBinding from = binding;
            if (name.StartsWith("Left ") && (name.Contains("Arm") || name.Contains("Forearm") || name.Contains("Shoulder") || name.Contains("Hand")))
                from.propertyName = "Right " + name.Substring(5);
            else if (name.StartsWith("LeftHand.")) from.propertyName = "RightHand." + name.Substring(9);
            AnimationCurve source = AnimationUtility.GetEditorCurve(swing, from) ?? AnimationUtility.GetEditorCurve(swing, binding);

            bool hips = name == "RootQ.x" || name == "RootQ.w"; // (it faces backwards: these are its roll and turn)
            bool trunk = hips || (name.StartsWith("Spine") || name.StartsWith("Chest") || name.StartsWith("UpperChest") || name.StartsWith("Neck") || name.StartsWith("Head"))
                         && (name.Contains("Twist") || name.Contains("Turn") || name.Contains("Left-Right") || name.Contains("Tilt"));
            var curve = new AnimationCurve();
            for (float t = 0f; t <= Length + 0.001f; t += 1f / 30f)
            {
                float value = source.Evaluate(Mathf.Repeat(time.Evaluate(t), swing.length));
                float landing = Mathf.Clamp01((t - 0.2f) / 0.1f) * Mathf.Clamp01((0.75f - t) / 0.3f);
                if (name.EndsWith(" Arm Front-Back")) value -= landing * Inward;
                if (name.EndsWith(" Arm Down-Up")) value += landing * Lift;
                if (name.EndsWith(" Forearm Stretch")) value = Mathf.Lerp(value, Mathf.Max(value, 0.8f), landing);
                curve.AddKey(t, trunk ? value * Turn : name.EndsWith("Stretched") ? -0.8f : value);
            }
            if (System.Array.TrueForAll(curve.keys, k => Mathf.Approximately(k.value, curve[0].value))) curve.keys = new[] { curve[0], curve[curve.length - 1] };
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(swing); // the way it faces, and what of it's root motion
        settings.startTime = 0f;
        settings.stopTime = Length;
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new[]
        {
            Event("TriggerAnimationLunge", 0.17f), Event("PlayHeavyAttack", 0.22f), Event("ActivateHitbox", 0.25f),
            Event("DeactivateHitbox", 0.42f), Event("OpenComboWindow", 0.52f), Event("EndAttack", 0.78f),
        });
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
    }

    private static AnimationEvent Event(string function, float time) => new AnimationEvent { functionName = function, time = time };
}
