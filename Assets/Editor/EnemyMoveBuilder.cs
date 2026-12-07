using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The enemies' own extra moves (Tools > Enemies > Build Moves), cut out of clips in the animation library that nothing
/// else uses, with no root motion (BaseEnemy moves them): the sidestep off the line of a blow (Evade_L / Evade_R), and
/// the ways they reel from one, by where it caught them (Flinch_Front / Back / Left / Right, and Flinch_Heavy), and their
/// parts in the moves two make together (Pack_*). They go on
/// the animators of the enemies built like a man: the grunt, the elite and the shield. BaseEnemy only uses them where
/// it finds the states.
/// </summary>
public static class EnemyMoveBuilder
{
    private const string Library1 = "Assets/Models/UAL1.fbx", Library2 = "Assets/Models/UAL2.fbx";
    private const string Folder = "Assets/Animation/Enemy Animations/";
    private static readonly string[] Controllers = { "BasicEnemyAnimController", "EliteEnemy", "ShieldEnemy" };

    [MenuItem("Tools/Enemies/Build Moves")]
    public static void Build()
    {
        var moves = new (string state, AnimationClip clip)[]
        {
            // The hop and its landing, quicker than the library has them; then up, the rest of the way.
            ("Evade_L", Bake(Library1, "Dodge_Left", "Evade_L", 0.5f, (0f, 0.05f), (0.3f, 0.6f), (0.5f, 1.25f))),
            ("Evade_R", Bake(Library1, "Dodge_Right", "Evade_R", 0.5f, (0f, 0.05f), (0.3f, 0.6f), (0.5f, 1.25f))),
            // Reeling: each the library's hit that throws the body the way a blow from there would.
            ("Flinch_Front", Bake(Library1, "Hit_Chest", "Flinch_Front", 0.35f, (0f, 0f), (0.35f, 0.33f))),
            ("Flinch_Back", Bake(Library1, "Hit_Stomach", "Flinch_Back", 0.45f, (0f, 0f), (0.45f, 0.66f))),   // folding forward
            ("Flinch_Left", Bake(Library1, "Hit_Shoulder_L", "Flinch_Left", 0.4f, (0f, 0f), (0.4f, 0.5f))),
            ("Flinch_Right", Bake(Library1, "Hit_Shoulder_R", "Flinch_Right", 0.4f, (0f, 0f), (0.4f, 0.5f))),
            // A heavy one: the same recoil (the clip opens bent right back), held, and slow to come out of. On its feet
            // throughout (the library's knockback throws the body off the floor and onto its back, which no enemy here gets up from).
            ("Flinch_Heavy", Bake(Library1, "Hit_Chest", "Flinch_Heavy", 0.6f, (0f, 0f), (0.3f, 0.05f), (0.6f, 0.33f))),
            ("Flinch_Head", Bake(Library1, "Hit_Head", "Flinch_Head", 0.35f, (0f, 0f), (0.35f, 0.42f))),
            // Moves made with another (BaseEnemy.Pack). Each holds its last pose long enough for the move to end it.
            ("Pack_Throw", Bake(Library2, "OverhandThrow", "Pack_Throw", 0.95f, (0f, 0.05f), (0.42f, 0.33f), (0.52f, 0.45f), (0.95f, 1.25f))),   // let go at about 0.47
            ("Pack_Brace", Bake(Library1, "Crouch_Enter", "Pack_Brace", 3f, (0f, 0f), (0.3f, 0.83f), (3f, 0.83f))),                            // down behind the shield, and held
            ("Pack_Leap", Lowered(Bake(Library2, "NinjaJump_Idle_Loop", "Pack_Leap", 2f, (0f, 0f), (2f, 2f)), 0.63f)),                                       // tucked, in the air
            ("Pack_Land", Bake(Library2, "NinjaJump_Land", "Pack_Land", 0.7f, (0f, 0.15f), (0.7f, 1.1f))),
            ("Pack_Lunge", Bake(Library2, "Sword_Dash_RM", "Pack_Lunge", 1.4f, (0f, 0f), (0.5f, 0.13f), (0.62f, 0.42f), (1f, 1f), (1.4f, 1.5f))), // coiled for half a second, then through
            ("Pack_Kick", Bake(Library1, "Kick", "Pack_Kick", 0.8f, (0f, 0f), (0.3f, 0.26f), (0.4f, 0.37f), (0.8f, 1f))),                      // lands at about 0.38
        };

        foreach (string name in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + name + ".controller");
            if (controller == null) { Debug.LogWarning("No animator " + name); continue; }
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach ((string state, AnimationClip clip) in moves) State(machine, state, clip);
            EditorUtility.SetDirty(controller);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Enemy moves built");
    }

    private static void State(AnimatorStateMachine machine, string name, AnimationClip clip)
    {
        AnimatorState state = null;
        foreach (ChildAnimatorState child in machine.states) if (child.state.name == name) state = child.state;
        if (state == null)
        {
            state = machine.AddState(name);
            AnimatorStateTransition back = state.AddTransition(machine.defaultState);
            back.hasExitTime = true;
            back.exitTime = 0.8f;
            back.hasFixedDuration = true;
            back.duration = 0.12f;
        }
        state.motion = clip;
        state.writeDefaultValues = true;
        if (name.StartsWith("Pack_")) state.tag = "Pack"; // BaseEnemy.PackEnd looks for it, to take an enemy out of one cut short
    }

    /// <summary>A clip of the library's, retimed: at each moment of the new clip, the moment of the old one it shows.</summary>
    private static AnimationClip Bake(string library, string source, string name, float length, params (float at, float from)[] remap)
    {
        AnimationClip from = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(library))
            if (o is AnimationClip c && c.name == "Armature|" + source) from = c;
        string path = Folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves();

        var time = new AnimationCurve();
        foreach ((float at, float t) in remap) time.AddKey(new Keyframe(at, t));
        if (_even)
            for (int i = 0; i < time.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(time, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(time, i, AnimationUtility.TangentMode.Linear);
            }
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(from))
        {
            string property = binding.propertyName;
            if (property.StartsWith("LeftHandT") || property.StartsWith("LeftHandQ") || property.StartsWith("RightHandT") || property.StartsWith("RightHandQ")) continue;
            AnimationCurve was = AnimationUtility.GetEditorCurve(from, binding);
            bool travel = property == "RootT.x" || property == "RootT.z"; // where it goes is BaseEnemy's to say
            var curve = new AnimationCurve();
            for (float t = 0f; t <= length + 0.001f; t += 1f / 30f)
                curve.AddKey(t, was.Evaluate(travel ? 0f : Mathf.Clamp(time.Evaluate(t), 0f, from.length)));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(from);
        settings.startTime = 0f;
        settings.stopTime = length;
        settings.loopTime = false;
        // Height stays in the pose. As root motion, BaseEnemy would add it to the body's position while it flinches, and a
        // clip cut short of where it started (or restarted by the next hit) would leave the enemy hanging off the floor.
        settings.loopBlendPositionY = true;
        settings.keepOriginalPositionY = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    // Lowered by that much (of the body's height): for a pose that hangs in the air, where it's the move that carries the
    // body there and the pose mustn't lift it a second time.
    private static AnimationClip Lowered(AnimationClip clip, float by)
    {
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.propertyName != "RootT.y") continue;
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            Keyframe[] keys = curve.keys;
            for (int i = 0; i < keys.Length; i++) keys[i].value -= by;
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys));
        }
        EditorUtility.SetDirty(clip);
        return clip;
    }

    // ---------------- The priest and the summoner (neither fights: SupportEnemy), and the summoner's rat
    private const string ModelFolder = "Assets/Models/Enemies/";

    /// <summary>
    /// The fallen priest, whole: its own clips out of the library (none used by anything else), its animator, and its
    /// prefab (the model with what every enemy carries, set as the caster's is). Run again after changing any of them.
    /// </summary>
    [MenuItem("Tools/Enemies/Build Fallen Priest")]
    public static void BuildPriest()
    {
        AnimatorController controller = SupportAnimator("FallenPriest", "Mending",
            Whole(Library2, "Idle_Lantern_Loop", "Priest_Idle", true),          // the crozier held up like a lantern
            Whole(Library1, "Walk_Formal_Loop", "Priest_Walk", true), Whole(Library2, "Walk_Bwd_Loop", "Priest_Back", true),
            Whole(Library1, "Spell_Simple_Enter", "Priest_Raise", false), Whole(Library1, "Spell_Simple_Idle_Loop", "Priest_Mend", true),
            Whole(Library1, "Spell_Simple_Exit", "Priest_Lower", false), Whole(Library1, "Death01", "Priest_Die", false));

        GameObject root = SupportBody("FallenPriest", "Fallen-Priest", controller, 2.45f, 5.1f, 0.55f, out var stage, out GameObject template);
        // Where the beam leaves the crozier: the light in its crook, which goes with the right hand.
        Transform point = Marker(root, "MendPoint", "RightHand", new Vector3(1.144f, 4.752f, 0.066f));
        SerializedObject fields = Fields(root.AddComponent<PriestEnemy>(), template, 80f, 20f, 2.6f);
        fields.FindProperty("mendPoint").objectReferenceValue = point;
        fields.ApplyModifiedPropertiesWithoutUndo();
        Finish(root, stage, template, "Fallen-Priest");
        Debug.Log("Fallen priest built");
    }

    /// <summary>The summoner the same way, and the bomb rat it calls (which is built first: the summoner's prefab holds it).</summary>
    [MenuItem("Tools/Enemies/Build Summoner And Rat")]
    public static void BuildSummoner()
    {
        BombRat rat = BuildRat();

        AnimatorController controller = SupportAnimator("PitSummoner", "Calling",
            Whole(Library2, "Zombie_Idle_Loop", "Summoner_Idle", true),            // bent under the cage
            Whole(Library2, "Zombie_Walk_Fwd_Loop", "Summoner_Walk", true), Whole(Library2, "Zombie_Walk_Bwd_Loop", "Summoner_Back", true),
            Whole(Library1, "Spell_Double_Enter", "Summoner_Raise", false), Whole(Library1, "Spell_Double_Idle_Loop", "Summoner_Call", true),
            Whole(Library1, "Spell_Double_Exit", "Summoner_Lower", false), Whole(Library1, "Death02", "Summoner_Die", false));

        GameObject root = SupportBody("PitSummoner", "Pit-Summoner", controller, 2.3f, 4.7f, 0.6f, out var stage, out GameObject template);
        // The top of the cage on its back, which goes with its chest: where the fire burns.
        Transform cage = Marker(root, "CageFire", "Chest", new Vector3(0f, 2.99f, -0.726f));
        SerializedObject fields = Fields(root.AddComponent<SummonerEnemy>(), template, 90f, 25f, 2.4f);
        fields.FindProperty("cage").objectReferenceValue = cage;
        fields.FindProperty("ratPrefab").objectReferenceValue = rat;
        fields.ApplyModifiedPropertiesWithoutUndo();
        Finish(root, stage, template, "Pit-Summoner");
        Debug.Log("Summoner and bomb rat built");
    }

    /// <summary>The skeleton archer the same way. It draws, holds and looses where the other two raise, hold and lower.</summary>
    [MenuItem("Tools/Enemies/Build Skeleton Archer")]
    public static void BuildArcher()
    {
        AnimatorController controller = SupportAnimator("SkeletonArcher", "Aiming",
            Whole(Library1, "Idle_Loop", "Archer_Idle", true),
            Whole(Library1, "Jog_Fwd_Loop", "Archer_Jog", true), Whole(Library1, "Jog_Bwd_Loop", "Archer_Back", true),
            Whole(Library2, "Bow_Notch", "Archer_Draw", false, 0.9f), Whole(Library2, "Bow_Aim_Neutral", "Archer_Aim", true),   // an arrow out and on the string in under a second
            Whole(Library2, "Bow_Shoot", "Archer_Loose", false),
            Whole(Library2, "Hit_Knockback", "Archer_Die", false));   // thrown onto its back, which it doesn't get up from

        GameObject root = SupportBody("SkeletonArcher", "Skeleton-Archer", controller, 2f, 4.1f, 0.5f, out var stage, out GameObject template);
        // The grip of its bow, which goes with the left hand: where its line and its arrow start.
        Transform bow = Marker(root, "BowPoint", "LeftHand", new Vector3(-1.452f, 1.87f, 0.143f));
        SerializedObject fields = Fields(root.AddComponent<ArcherEnemy>(), template, 60f, 20f, 3.6f);
        fields.FindProperty("bowPoint").objectReferenceValue = bow;
        fields.FindProperty("awarenessRange").floatValue = 32f; // it has to know of the player from as far as it shoots
        fields.FindProperty("keepFromPlayer").floatValue = 7f;
        fields.ApplyModifiedPropertiesWithoutUndo();
        Finish(root, stage, template, "Skeleton-Archer");
        Debug.Log("Skeleton archer built");
    }

    // The rat: its own model and clips (it isn't built like a man, so nothing of the library's fits it), turned to face
    // the way it runs, with a bomb on its back.
    private static BombRat BuildRat()
    {
        GameObject bombPrefab = BuildBomb(); // first: importing its model is not for the middle of building the rat
        string model = ModelFolder + "BombRat.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(model);
        ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation take in takes) take.loopTime = take.name.Contains("Run") || take.name.Contains("Walk") || take.name.Contains("Idle");
        importer.clipAnimations = takes;
        importer.SaveAndReimport();
        AnimationClip Take(string name)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(model)) if (o is AnimationClip c && c.name == "Rat_Rig|" + name) return c;
            return null;
        }

        AssetDatabase.DeleteAsset(Folder + "BombRat.controller");
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + "BombRat.controller");
        foreach (string name in new[] { "Speed", "VelocityX", "VelocityZ" }) controller.AddParameter(name, AnimatorControllerParameterType.Float);
        foreach (string name in new[] { "Arm", "Die" }) controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        machine.defaultState = Plain(machine, "Run", Take("Run"));
        foreach ((string state, string take) in new[] { ("Arm", "Attack.Begin"), ("Die", "Die") })
        {
            AnimatorStateTransition into = machine.AddAnyStateTransition(Plain(machine, state, Take(take)));
            into.AddCondition(AnimatorConditionMode.If, 0f, state);
            into.hasFixedDuration = true;
            into.duration = 0.08f;
            into.canTransitionToSelf = false;
        }
        EditorUtility.SetDirty(controller);

        var template = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Caster-anims.prefab");
        var stage = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Bomb-Rat");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, stage);
        root.tag = template.tag;
        root.layer = template.layer;

        var body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(model), stage);
        body.name = "Rat";
        body.transform.SetParent(root.transform, false);
        body.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // the model looks back along its own forward
        body.transform.localScale = Vector3.one * 1.6f;
        SkinnedMeshRenderer skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
        skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BombRatDissolve.mat");
        var animator = body.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;

        foreach (System.Type type in new[] { typeof(NavMeshAgent), typeof(DissolveExample.DissolveChilds) })
        {
            UnityEditorInternal.ComponentUtility.CopyComponent(template.GetComponent(type));
            UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
        }
        var agent = root.GetComponent<NavMeshAgent>();
        agent.radius = 0.3f;
        agent.height = 0.7f;
        agent.speed = 7.5f;
        agent.acceleration = 40f;
        agent.angularSpeed = 720f;
        var hit = root.AddComponent<SphereCollider>();
        hit.center = new Vector3(0f, 0.4f, 0f);
        hit.radius = 0.5f; // generous: it's small, fast and meant to be killable

        // The bomb (its own prefab, built below): sat on its back, going with its spine.
        Transform spine = null;
        foreach (Transform t in body.GetComponentsInChildren<Transform>()) if (t.name == "Backbone") spine = t;
        var bomb = (GameObject)PrefabUtility.InstantiatePrefab(bombPrefab, stage);
        bomb.name = "Bomb";
        bomb.transform.SetParent(spine != null ? spine : body.transform, false);
        bomb.transform.position = root.transform.TransformPoint(new Vector3(0f, 0.38f, 0.02f));
        bomb.transform.rotation = Quaternion.identity;
        float under = Mathf.Max(0.0001f, bomb.transform.parent.lossyScale.x);
        bomb.transform.localScale = Vector3.one * (0.29f / under); // the iron of it about a quarter of a metre through

        SerializedObject fields = Fields(root.AddComponent<BombRat>(), template, 1f, 0f, 7.5f);
        fields.FindProperty("bomb").objectReferenceValue = bomb.transform;
        fields.FindProperty("fuse").objectReferenceValue = bomb.transform.Find("FuseTip");
        fields.ApplyModifiedPropertiesWithoutUndo();

        string path = PrefabFolder + "Bomb-Rat.prefab";
        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(stage);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<BombRat>();
    }

    // The bomb the rat carries, as a prefab of its own (Rat-Bomb): its model in the dissolving material the enemies
    // wear, and a marker at the tip of its fuse. It stands on its own origin, so it swells up and out from the rat's back.
    private static GameObject BuildBomb()
    {
        string model = ModelFolder + "RatBomb.fbx", look = "Assets/Materials/RatBombDissolve.mat", path = PrefabFolder + "Rat-Bomb.prefab";
        var importer = (ModelImporter)AssetImporter.GetAtPath(model);
        importer.bakeAxisConversion = true;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();

        if (AssetDatabase.LoadAssetAtPath<Material>(look) == null) AssetDatabase.CopyAsset("Assets/Materials/BombRatDissolve.mat", look);
        var material = AssetDatabase.LoadAssetAtPath<Material>(look);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ModelFolder + "RatBomb_Tex.png"));
        material.SetColor("_BaseColor", Color.white); // untinted: BombRat heats it from here as it arms
        material.SetFloat("_Dissolve", 0f);
        EditorUtility.SetDirty(material);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(model);
        var stage = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var bomb = new GameObject("Rat-Bomb");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(bomb, stage);
        bomb.AddComponent<MeshFilter>().sharedMesh = mesh;
        var shell = bomb.AddComponent<MeshRenderer>();
        shell.sharedMaterial = material;
        shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        Vector3 tip = Vector3.zero; // the highest point of it is the end of its fuse
        foreach (Vector3 v in mesh.vertices) if (v.y > tip.y) tip = v;
        var fuse = new GameObject("FuseTip");
        fuse.transform.SetParent(bomb.transform, false);
        fuse.transform.localPosition = tip;

        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(bomb, path);
        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(stage);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // The animator the two share the shape of: standing and walking by its speed, backing off, and the one thing it does
    // (raise, hold while the named flag is up, lower), reeling as the others built like a man do, and dying.
    private static AnimatorController SupportAnimator(string file, string busy, AnimationClip idle, AnimationClip walk, AnimationClip back,
        AnimationClip raise, AnimationClip hold, AnimationClip lower, AnimationClip die)
    {
        AssetDatabase.DeleteAsset(Folder + file + ".controller"); // made afresh: one written over the last loses the prefab its hold on it
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + file + ".controller");
        foreach (string name in new[] { "Speed", "VelocityX", "VelocityZ", "LightRandom" }) controller.AddParameter(name, AnimatorControllerParameterType.Float);
        foreach (string name in new[] { "LightAttack", "HeavyAttack", "ChargeAttack", "HitReaction", "Die" }) controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
        foreach (string name in new[] { "Stunned", "Backing", busy }) controller.AddParameter(name, AnimatorControllerParameterType.Bool);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimatorState move = controller.CreateBlendTreeInController("Move", out BlendTree tree);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 1.8f);
        machine.defaultState = move;
        AnimatorState backing = Plain(machine, "Back", back), raising = Plain(machine, "Raise", raise), holding = Plain(machine, "Hold", hold),
            lowering = Plain(machine, "Lower", lower), dying = Plain(machine, "Die", die);

        Go(move, backing, 0.2f).AddCondition(AnimatorConditionMode.If, 0f, "Backing");
        Go(backing, move, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Backing");
        Go(move, raising, 0.12f).AddCondition(AnimatorConditionMode.If, 0f, busy);
        Go(backing, raising, 0.12f).AddCondition(AnimatorConditionMode.If, 0f, busy);
        Go(raising, lowering, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0f, busy);   // broken off before it took hold
        After(raising, holding, 0.9f, 0.1f);
        Go(holding, lowering, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, busy);
        Go(lowering, raising, 0.1f).AddCondition(AnimatorConditionMode.If, 0f, busy);
        After(lowering, move, 0.8f, 0.15f);
        AnimatorStateTransition death = machine.AddAnyStateTransition(dying);
        death.AddCondition(AnimatorConditionMode.If, 0f, "Die");
        death.hasFixedDuration = true;
        death.duration = 0.1f;
        death.canTransitionToSelf = false;

        foreach (string flinch in new[] { "Flinch_Front", "Flinch_Back", "Flinch_Left", "Flinch_Right", "Flinch_Heavy", "Flinch_Head" })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + flinch + ".anim");
            if (clip != null) State(machine, flinch, clip);
        }
        EditorUtility.SetDirty(controller);
        return controller;
    }

    // The model, off to one side of the open scene, with what the caster's prefab has on it (the caster being the
    // nearest thing to either): its tag and layer, its agent, a collider to its own size, and its dissolving.
    private static GameObject SupportBody(string model, string name, AnimatorController controller, float middle, float height, float radius,
        out UnityEngine.SceneManagement.Scene stage, out GameObject template)
    {
        template = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Caster-anims.prefab");
        stage = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + model + ".fbx"), stage);
        root.name = name;
        root.tag = template.tag;
        root.layer = template.layer;
        root.transform.localScale = template.transform.localScale;
        SkinnedMeshRenderer skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
        skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + model + "Dissolve.mat");
        skin.gameObject.layer = template.GetComponentInChildren<SkinnedMeshRenderer>().gameObject.layer;

        var animator = root.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = template.GetComponent<Animator>().cullingMode;

        foreach (System.Type type in new[] { typeof(NavMeshAgent), typeof(CapsuleCollider), typeof(DissolveExample.DissolveChilds) })
        {
            UnityEditorInternal.ComponentUtility.CopyComponent(template.GetComponent(type));
            UnityEditorInternal.ComponentUtility.PasteComponentAsNew(root);
        }
        var body = root.GetComponent<CapsuleCollider>();
        body.center = new Vector3(0f, middle, 0f);
        body.height = height;
        body.radius = radius;
        return root;
    }

    // A point on the model that goes with one of its bones. Given where it is on the model as built; if the model's
    // been mirrored on the way in, the nearer to its surface of that and its mirror image is taken.
    private static Transform Marker(GameObject root, string name, string bone, Vector3 at)
    {
        Vector3 mirrored = new Vector3(-at.x, at.y, at.z);
        float there = float.MaxValue, other = float.MaxValue;
        foreach (Vector3 v in root.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.vertices)
        {
            there = Mathf.Min(there, Vector3.Distance(v, at));
            other = Mathf.Min(other, Vector3.Distance(v, mirrored));
        }
        Transform parent = root.transform;
        foreach (Transform t in root.GetComponentsInChildren<Transform>()) if (t.name == bone) parent = t;
        var marker = new GameObject(name).transform;
        marker.SetParent(parent, false);
        marker.position = root.transform.TransformPoint(there <= other ? at : mirrored);
        return marker;
    }

    // What every enemy's set with (what it sees by, what it hits, its hit effect...), as the caster has it; then its own.
    private static SerializedObject Fields(BaseEnemy enemy, GameObject template, float health, float xp, float speed)
    {
        var from = new SerializedObject(template.GetComponent<BaseEnemy>());
        var to = new SerializedObject(enemy);
        SerializedProperty field = from.GetIterator();
        for (bool enter = true; field.NextVisible(enter); enter = false)
            if (field.name != "m_Script" && to.FindProperty(field.propertyPath) != null) to.CopyFromSerializedProperty(field);
        to.FindProperty("maxHealth").floatValue = health;
        to.FindProperty("xpValue").floatValue = xp;
        to.FindProperty("chaseSpeed").floatValue = speed;
        return to;
    }

    private static void Finish(GameObject root, UnityEngine.SceneManagement.Scene stage, GameObject template, string prefab)
    {
        Transform bar = template.transform.Find("HealthBarCanvas");
        if (bar != null) Object.Instantiate(bar.gameObject, root.transform).name = "HealthBarCanvas";

        string path = PrefabFolder + prefab + ".prefab";
        AssetDatabase.SaveAssets(); // the animator on disk before the prefab that points at it
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(stage);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); // or it stays as it was read before the animator was
    }

    private static AnimatorState Plain(AnimatorStateMachine machine, string name, AnimationClip clip)
    {
        AnimatorState state = machine.AddState(name);
        state.motion = clip;
        return state;
    }

    private static AnimatorStateTransition Go(AnimatorState from, AnimatorState to, float blend)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = blend;
        return transition;
    }

    private static void After(AnimatorState from, AnimatorState to, float at, float blend)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = at;
        transition.hasFixedDuration = true;
        transition.duration = blend;
    }

    /// <summary>A clip of the library's from end to end at its own pace, kept on the spot like the rest.</summary>
    private static AnimationClip Whole(string library, string source, string name, bool loop, float seconds = 0f)
    {
        float length = 0f;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(library))
            if (o is AnimationClip c && c.name == "Armature|" + source) length = c.length;
        _even = true;
        if (seconds <= 0f) seconds = length; // or the whole of it in that long
        AnimationClip clip = Bake(library, source, name, seconds, (0f, 0f), (seconds, length));
        _even = false;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return clip;
    }

    private static bool _even; // Bake's retiming runs straight from key to key (no easing at each): for Whole

    // ---------------- Where they're hit, and what they hit with
    private const string PrefabFolder = "Assets/Prefabs/Enemies/";

    /// <summary>
    /// Gives the enemies built like a man their hurt zones (a ball on the head, the chest and hips, the knees and feet:
    /// EnemyHurtZones), and turns on limb hitboxes for the ones that fight with their hands and feet (the grunt, and the
    /// shield's punch; the elite's blade is already its own hitbox).
    /// </summary>
    [MenuItem("Tools/Enemies/Build Hit And Hurt Boxes")]
    public static void BuildBoxes()
    {
        foreach ((string name, bool limbs) in new[] { ("Demon-Grunt", true), ("Shield-Skelly", true), ("Demon-Elite", false) })
        {
            string path = PrefabFolder + name + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Animator animator = root.GetComponentInChildren<Animator>();
            float size = Mathf.Max(0.01f, root.transform.lossyScale.y) / 0.5f; // the radii below are for an enemy at half scale, as these are

            var zones = root.GetComponent<EnemyHurtZones>();
            if (zones == null) zones = root.AddComponent<EnemyHurtZones>();
            var list = new System.Collections.Generic.List<EnemyHurtZones.Zone>();
            void Add(HurtZone where, HumanBodyBones bone, float radius)
            {
                Transform t = animator.GetBoneTransform(bone);
                if (t != null) list.Add(new EnemyHurtZones.Zone { Where = where, Bone = t, Radius = radius * size });
            }
            Add(HurtZone.Head, HumanBodyBones.Head, 0.32f);
            Add(HurtZone.Body, animator.GetBoneTransform(HumanBodyBones.Chest) != null ? HumanBodyBones.Chest : HumanBodyBones.Spine, 0.5f);
            Add(HurtZone.Body, HumanBodyBones.Hips, 0.42f);
            Add(HurtZone.Legs, HumanBodyBones.LeftLowerLeg, 0.3f);
            Add(HurtZone.Legs, HumanBodyBones.RightLowerLeg, 0.3f);
            Add(HurtZone.Legs, HumanBodyBones.LeftFoot, 0.25f);
            Add(HurtZone.Legs, HumanBodyBones.RightFoot, 0.25f);
            zones.Zones = list.ToArray();

            var so = new SerializedObject(root.GetComponent<BaseEnemy>());
            so.FindProperty("limbHitboxes").boolValue = limbs;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Enemy hit and hurt boxes built");
    }
}
