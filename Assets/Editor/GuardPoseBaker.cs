using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Bakes the Guard gauntlet's arm clips on the knight's own rig (Tools > Guard > Bake Clips), with
/// <see cref="BowPoseBaker"/>'s tools, and puts them on the player's animator as a "Guard" layer (the arms only).
///
///  - Guard_Hold: forearms crossed in front of the chest, fists by the chin.
///  - Guard_Hit (0.3 s): a blocked hit drives the cross back towards the body, then it comes up again.
///  - Guard_Parry (0.4 s): the cross is thrown open, down and out.
/// </summary>
public static class GuardPoseBaker
{
    private const string Folder = "Assets/Animation/Guard";
    private const string ControllerPath = "Assets/Animation/PlayerAnimator.controller";
    private const string MaskPath = "Assets/Animation/BowUpperBody.mask";

    [MenuItem("Tools/Guard/Bake Clips")]
    public static void Bake()
    {
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab"));
        try
        {
            root.hideFlags = HideFlags.HideAndDontSave;
            root.transform.SetPositionAndRotation(new Vector3(0f, -500f, 0f), Quaternion.identity);
            Animator animator = root.GetComponentInChildren<Animator>();
            var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            HumanPose At(float jolt, float open)
            {
                Pose(animator, jolt, open);
                return Read(handler);
            }

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Animation", "Guard");
            BowPoseBaker.Write(Folder + "/Guard_Hold.anim", new List<(float, HumanPose)> { (0f, At(0f, 0f)), (1f, At(0f, 0f)) });
            BowPoseBaker.Write(Folder + "/Guard_Hit.anim", new List<(float, HumanPose)> { (0f, At(0f, 0f)), (0.05f, At(1f, 0f)), (0.3f, At(0f, 0f)) });
            BowPoseBaker.Write(Folder + "/Guard_Parry.anim", new List<(float, HumanPose)> { (0f, At(0f, 0f)), (0.1f, At(0f, 1f)), (0.4f, At(0f, 0.8f)) });
            handler.Dispose();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        foreach (string clip in new[] { "Guard_Hold", "Guard_Hit", "Guard_Parry" })
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Folder}/{clip}.anim"));
        AddLayer();
    }

    /// <param name="jolt">1 = driven back by a hit.</param>
    /// <param name="open">1 = thrown open by a parry.</param>
    public static void Pose(Animator animator, float jolt, float open)
    {
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
        BowPoseBaker.Sample(animator, "Armature|Idle_No_Loop", 0f);

        Vector3 up = Vector3.up, forward = animator.transform.forward, side = Vector3.Cross(up, forward);
        Vector3 chest = Vector3.Lerp(Bone(HumanBodyBones.LeftUpperArm).position, Bone(HumanBodyBones.RightUpperArm).position, 0.5f);

        for (int s = -1; s <= 1; s += 2) // -1 left, 1 right
        {
            bool right = s > 0;
            Transform upper = Bone(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            Transform lower = Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            Transform hand = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);

            // Crossed: the hand past the middle, at the chin, out in front; the right forearm in front of the left.
            Vector3 crossed = chest + up * (reach * 0.16f) - side * (s * reach * 0.2f)
                              + forward * (reach * ((right ? 0.72f : 0.6f) - 0.16f * jolt)) - up * (0.04f * jolt);
            Vector3 thrown = upper.position + side * (s * reach * 0.72f) - up * (reach * 0.3f) + forward * (reach * 0.45f);
            Vector3 target = Vector3.Lerp(crossed, thrown, open);
            Vector3 elbow = upper.position + side * (s * reach * 0.5f) - up * (reach * 0.55f) + forward * (reach * 0.3f);
            BowPoseBaker.Solve(upper, lower, hand, target, elbow);
        }
    }

    private static HumanPose Read(HumanPoseHandler handler)
    {
        var pose = new HumanPose();
        handler.GetHumanPose(ref pose);
        for (int i = 0; i < HumanTrait.MuscleCount; i++) // both fists shut
        {
            string name = HumanTrait.MuscleName[i];
            if (name.EndsWith("Stretched")) pose.muscles[i] = -0.8f;
        }
        return pose;
    }

    private static void AddLayer()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        foreach (AnimatorControllerLayer existing in controller.layers)
            if (existing.name == "Guard") return;

        controller.AddLayer("Guard");
        AnimatorControllerLayer[] layers = controller.layers;
        AnimatorControllerLayer layer = layers[layers.Length - 1];
        layer.avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        layer.blendingMode = AnimatorLayerBlendingMode.Override;
        layer.defaultWeight = 0f;
        controller.layers = layers;

        AnimatorState Add(string name)
        {
            AnimatorState state = layer.stateMachine.AddState(name);
            state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Folder}/{name}.anim");
            return state;
        }
        layer.stateMachine.defaultState = Add("Guard_Hold");
        AnimatorStateTransition back = Add("Guard_Hit").AddTransition(layer.stateMachine.defaultState);
        back.hasExitTime = true;
        back.exitTime = 1f;
        back.duration = 0.05f;
        Add("Guard_Parry");
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
    }
}
