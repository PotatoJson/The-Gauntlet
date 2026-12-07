using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Tools > Enemies > Sandbox Panel: makes the enemies in the open scene do things on demand, in play mode. Made for
/// Assets/Scenes/EnemiesSandbox, but it works on whatever scene is playing. Pick an enemy (here, or by clicking it in
/// the Scene or Hierarchy), then:
///   Moves       its own attacks, a sidestep, a flinch from each side, a stun. Its AI runs (a move is the AI's own
///               code, started for it), so it carries on by itself afterwards.
///   Animation   any state of its animator, played on the spot with its AI held, at any speed, or scrubbed by hand.
///   Sync moves  any of the moves two make together, on the nearest pair that can.
/// It's an editor window that reaches into the enemies by name: nothing in the game knows of it, and a button whose
/// method has been renamed simply isn't drawn.
/// </summary>
public class EnemySandboxPanel : EditorWindow
{
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    // Each kind's own attacks: what the button says, and the method (no arguments; a coroutine is started) that does it.
    private static readonly (Type type, string label, string method)[] Moves =
    {
        (typeof(BasicEnemy), "Light attack", "LightAttack"), (typeof(BasicEnemy), "Heavy attack", "HeavyAttack"), (typeof(BasicEnemy), "Charge", "ChargeAttack"),
        (typeof(EliteEnemy), "Sword swing", "LightAttack"), (typeof(EliteEnemy), "Sword slam", "SwordSlam"), (typeof(EliteEnemy), "Charge and slam", "ChargeAttack"),
        (typeof(ShieldEnemy), "Shield bash", "ShieldBash"), (typeof(ShieldEnemy), "Raise shield", "BeginBlock"),
        (typeof(SpinningEnemy), "Wake pose", "TriggerAggroPose"), (typeof(SpinningEnemy), "Spin attack", "LightAttack"),
        (typeof(CasterEnemy), "Channel fireballs", "StartChanneling"),
        (typeof(EyeEnemy), "Shoot", "ShootFireball"),
        (typeof(BiterEnemy), "Bite", "LightAttack"),
        (typeof(SummonerEnemy), "Call a rat", "Call"),
        (typeof(ArcherEnemy), "Draw and shoot", "Draw"),
        (typeof(BombRat), "Blow now", "SetOff"), (typeof(BombRat), "Fizzle", "Fizzle"),
        (typeof(DemonBoss), "Attack", "LightAttack"), (typeof(DemonBoss), "Charge", "ChargeAttack"), (typeof(DemonBoss), "Dodge", "DodgeRoutine"),
        (typeof(HellLord), "Sword", "LightAttack"), (typeof(HellLord), "Beam", "BeamAttack"), (typeof(HellLord), "Cast", "StartCastSequence"),
        (typeof(InkShadow), "Sword slam", "SwordSlam"), (typeof(InkShadow), "Grab", "Grab"), (typeof(InkShadow), "Lunge", "LungeAt"),
        (typeof(InkShadow), "Turn sweep", "TurnSweep"), (typeof(InkShadow), "Strafe", "Strafe"), (typeof(InkShadow), "Throw sword", "ThrowAndWarp"),
        (typeof(InkShadow), "Dodge", "Dodge"), (typeof(InkShadow), "Phase-two special", "StartSpecial"),
    };

    // The moves two make together (BaseEnemy.Pack): the button, the move, who it takes, and whether a pair fits it.
    private static readonly (string label, string move, string needs, Func<BaseEnemy, BaseEnemy, bool> fits)[] Syncs =
    {
        ("Throw", "PackLaunch", "a grunt, elite or shield, and a grunt or biter", (a, b) => Brawler(a) && (b is BasicEnemy || b.Pack == BaseEnemy.PackKind.Small)),
        ("Pincer", "PackPincer", "an elite and another grunt, elite or shield", (a, b) => a is EliteEnemy && Brawler(a) && Brawler(b)),
        ("Kicked spinner", "PackBowl", "a grunt, elite or shield, and a spinner", (a, b) => Brawler(a) && b.Pack == BaseEnemy.PackKind.Spinner),
        ("Fire lob", "PackFirebrand", "a caster, and a grunt, elite or shield", (a, b) => a.Pack == BaseEnemy.PackKind.Caster && Brawler(b)),
        ("Crossfire", "PackCrossfire", "two eyes", (a, b) => a.Pack == BaseEnemy.PackKind.Shooter && b.Pack == BaseEnemy.PackKind.Shooter),
    };

    private const float SyncReach = 25f; // a pair for a sync move is looked for this near the player

    private BaseEnemy _enemy;
    private Vector2 _scroll;
    private string _note = "";
    private RuntimeAnimatorController _statesOf;
    private readonly List<string> _states = new List<string>();
    private string _state = "";
    private float _scrub;
    private bool _showEnemies = true, _showStates = true;

    [MenuItem("Tools/Enemies/Sandbox Panel")]
    private static void Open() => GetWindow<EnemySandboxPanel>("Enemy Sandbox");

    private void OnInspectorUpdate() => Repaint(); // the readouts, ten times a second

    private void OnSelectionChange()
    {
        BaseEnemy picked = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BaseEnemy>(true) : null;
        if (picked != null) _enemy = picked;
        Repaint();
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        bool playing = EditorApplication.isPlaying;
        Transform player = playing ? GameObject.FindGameObjectWithTag("Player")?.transform : null;

        if (!playing) EditorGUILayout.HelpBox("Enter play mode to drive the enemies. Out of it, only the list below works: which enemies are switched on.", MessageType.Info);
        else DrawPlayer(player);

        DrawEnemies(player);
        if (playing && _enemy != null && _enemy.gameObject.activeInHierarchy)
        {
            DrawSelected(player);
            DrawMoves();
            DrawAnimation();
        }
        if (playing) DrawSyncs(player);

        if (_note != "") EditorGUILayout.HelpBox(_note, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    // ---------------- The player, and time
    private void DrawPlayer(Transform player)
    {
        EditorGUILayout.LabelField("Player", EditorStyles.boldLabel);
        PlayerHealth.DebugInvincible = EditorGUILayout.Toggle(new GUIContent("Can't be hurt", "Hits still land and show; they take no health."), PlayerHealth.DebugInvincible);
        using (new EditorGUILayout.HorizontalScope())
        {
            Time.timeScale = EditorGUILayout.Slider(new GUIContent("Game speed", "The whole game's: 0 freezes it, 0.25 is slow motion."), Time.timeScale, 0f, 2f);
            if (GUILayout.Button("1x", GUILayout.Width(32))) Time.timeScale = 1f;
        }
        using (new EditorGUI.DisabledScope(player == null || _enemy == null || !_enemy.gameObject.activeInHierarchy))
            if (GUILayout.Button(new GUIContent("Put the player in front of the picked enemy", "Six metres in front of it, facing it.")))
            {
                Vector3 at = _enemy.transform.position + _enemy.transform.forward * 6f;
                if (NavMesh.SamplePosition(at, out NavMeshHit hit, 4f, NavMesh.AllAreas)) at = hit.position;
                Vector3 look = _enemy.transform.position - at;
                player.GetComponent<PlayerHealth>().TeleportTo(at + Vector3.up * 0.1f, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
            }
    }

    // ---------------- Which enemies there are, and which are switched on
    private void DrawEnemies(Transform player)
    {
        _showEnemies = EditorGUILayout.Foldout(_showEnemies, "Enemies in the scene", true, EditorStyles.foldoutHeader);
        if (!_showEnemies) return;

        BaseEnemy[] all = FindObjectsByType<BaseEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
        foreach (BaseEnemy enemy in all)
            using (new EditorGUILayout.HorizontalScope())
            {
                bool on = EditorGUILayout.Toggle(enemy.gameObject.activeSelf, GUILayout.Width(16));
                if (on != enemy.gameObject.activeSelf)
                {
                    if (!EditorApplication.isPlaying) Undo.RecordObject(enemy.gameObject, "Switch enemy on or off"); // in play mode it's only for this run
                    enemy.gameObject.SetActive(on);
                }
                string far = player != null && on ? "  " + Vector3.Distance(player.position, enemy.transform.position).ToString("F0") + " m" : "";
                if (GUILayout.Toggle(enemy == _enemy, enemy.name + "  (" + enemy.GetType().Name + ")" + far, EditorStyles.miniButton) && enemy != _enemy)
                {
                    _enemy = enemy;
                    Selection.activeGameObject = enemy.gameObject;
                }
            }
    }

    // ---------------- The picked enemy: what it's doing, and its AI
    private void DrawSelected(Transform player)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(_enemy.name + "  (" + _enemy.GetType().Name + ")", EditorStyles.boldLabel);

        var doing = new List<string>();
        foreach ((string field, string says) in new[] { ("isAware", "awake"), ("isEngaged", "engaged"), ("isAttacking", "attacking"), ("isCharging", "charging"), ("isInHitStun", "flinching"), ("isStunned", "stunned") })
            if (Get<bool>(_enemy, field)) doing.Add(says);
        if (_enemy.Evading) doing.Add("sidestepping");
        if (_enemy.InPackMove) doing.Add("in a sync move");
        if (_enemy.GroupAIActive) doing.Add(_enemy.HasAttackToken ? "its turn" : "waiting its turn");
        Animator animator = AnimatorOf(_enemy);
        string state = animator != null ? StateName(animator) : "";
        EditorGUILayout.LabelField((doing.Count > 0 ? string.Join(", ", doing) : "idle") + (state != "" ? "   |   playing: " + state : ""), EditorStyles.wordWrappedMiniLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            bool held = !_enemy.enabled;
            bool hold = GUILayout.Toggle(held, new GUIContent("Hold its AI", "It stops thinking and stands where it is, so an animation can be played on it. Any move lets it go again."), "Button");
            if (hold != held) Hold(_enemy, hold);
            if (GUILayout.Button(new GUIContent("Wake it", "As if it had just seen the player."))) { Hold(_enemy, false); Wake(_enemy); _note = _enemy.name + " is awake."; }
            if (GUILayout.Button(new GUIContent("Cut its move short", "Drops the attack, charge, flinch or stun it's in, so the next move can start at once. Rough on a boss in the middle of a special."))) { Free(_enemy); _note = _enemy.name + " is free."; }
            if (GUILayout.Button(new GUIContent("Wound it", "Takes 40% of its full health off it (never the last of it): something for a priest to mend."))) Wound(_enemy);
            if (GUILayout.Button(new GUIContent("Kill it", "For its death. Stop and start play to have it back."))) { Hold(_enemy, false); _enemy.TakeDamage(1000000f); }
        }
    }

    // ---------------- Its moves
    private void DrawMoves()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Moves", EditorStyles.boldLabel);
        Row(4, row =>
        {
            foreach ((Type type, string label, string method) in Moves)
                if (type == _enemy.GetType() && Method(type, method) != null && row(label)) Do(label, method);
        });

        Vector3 forward = _enemy.transform.forward, right = _enemy.transform.right;
        Row(4, row =>
        {
            // A sidestep goes to the side of the blow it's already on: so the blow's put at its other shoulder.
            if (row("Sidestep left")) Sidestep(right);
            if (row("Sidestep right")) Sidestep(-right);
            if (row("Stun 2 s")) { Hold(_enemy, false); Wake(_enemy); _enemy.ApplyStun(2f); _note = _enemy.name + ": stunned."; }
        });
        Row(3, row =>
        {
            // A flinch is told which way the blow was travelling: one from the front travels back along its forward.
            if (row("Flinch: hit from front")) Flinch(-forward, false, HurtZone.Body);
            if (row("from behind")) Flinch(forward, false, HurtZone.Body);
            if (row("on its left side")) Flinch(right, false, HurtZone.Body);
            if (row("on its right side")) Flinch(-right, false, HurtZone.Body);
            if (row("on the head")) Flinch(-forward, false, HurtZone.Head);
            if (row("a heavy one")) Flinch(-forward, true, HurtZone.Body);
        });
    }

    private void Do(string label, string method)
    {
        Hold(_enemy, false);
        if (Busy(_enemy)) return;
        Wake(_enemy);
        object result = Method(_enemy.GetType(), method).Invoke(_enemy, null);
        if (result is IEnumerator routine) _enemy.StartCoroutine(routine);
        _note = _enemy.name + ": " + label + ".";
    }

    private void Sidestep(Vector3 blowFromSide)
    {
        Hold(_enemy, false);
        if (Busy(_enemy)) return;
        Wake(_enemy);
        // Its own sidestep, with the dice and the wait since the last one taken out for this once.
        float chance = Get<float>(_enemy, "evadeChance");
        Set(_enemy, "evadeChance", 1f);
        Set(_enemy, "_nextEvade", 0f);
        bool stepped = _enemy.TryEvade(_enemy.transform.position + blowFromSide, -_enemy.transform.forward);
        Set(_enemy, "evadeChance", chance);
        _note = stepped ? _enemy.name + ": sidestep." : _enemy.name + " didn't step: this kind has no sidestep, or there's no floor that way.";
    }

    private void Flinch(Vector3 along, bool heavy, HurtZone zone)
    {
        if (_enemy.InPackMove) return;
        Hold(_enemy, false);
        Wake(_enemy);
        _enemy.StruckFrom(along, heavy, zone);
        Method(_enemy.GetType(), "EnterHitStun")?.Invoke(_enemy, null);
        _note = _enemy.name + ": flinch.";
    }

    // ---------------- Its animator
    private void DrawAnimation()
    {
        Animator animator = AnimatorOf(_enemy);
        if (animator == null) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Animation", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            animator.speed = EditorGUILayout.Slider(new GUIContent("Its speed", "This enemy's animation alone: 0 freezes the pose."), animator.speed, 0f, 2f);
            if (GUILayout.Button("1x", GUILayout.Width(32))) animator.speed = 1f;
        }
        using (new EditorGUI.DisabledScope(_state == ""))
        {
            float at = EditorGUILayout.Slider(new GUIContent("Scrub " + _state, "Drag through the state last played below, frozen at that point."), _scrub, 0f, 1f);
            if (!Mathf.Approximately(at, _scrub))
            {
                _scrub = at;
                Hold(_enemy, true);
                animator.speed = 0f;
                animator.Play(_state, 0, _scrub);
            }
        }

        States(animator);
        _showStates = EditorGUILayout.Foldout(_showStates, "Play a state (" + _states.Count + "), with its AI held", true);
        if (!_showStates) return;
        Row(3, row =>
        {
            foreach (string state in _states)
                if (row(state))
                {
                    Hold(_enemy, true);
                    if (animator.speed == 0f) animator.speed = 1f;
                    animator.CrossFadeInFixedTime(state, 0.1f, 0, 0f);
                    _state = state;
                    _scrub = 0f;
                    _note = _enemy.name + " plays " + state + " with its AI held. Any move, or the Hold button, lets it go.";
                }
        });
    }

    // The states of its controller's first layer, by the name the animator knows each by.
    private void States(Animator animator)
    {
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == _statesOf) return;
        _statesOf = controller;
        _states.Clear();
        _state = "";
        while (controller is AnimatorOverrideController over) controller = over.runtimeAnimatorController;
        if (controller is AnimatorController asset && asset.layers.Length > 0) Collect(asset.layers[0].stateMachine, "", animator);
        _states.Sort(string.CompareOrdinal);
    }

    private void Collect(AnimatorStateMachine machine, string path, Animator animator)
    {
        foreach (ChildAnimatorState child in machine.states)
        {
            string name = child.state.name;
            _states.Add(animator.HasState(0, Animator.StringToHash(name)) || path == "" ? name : path + name);
        }
        foreach (ChildAnimatorStateMachine sub in machine.stateMachines) Collect(sub.stateMachine, path + sub.stateMachine.name + ".", animator);
    }

    private string StateName(Animator animator)
    {
        States(animator);
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        foreach (string state in _states)
            if (now.IsName(state)) return state + " " + Mathf.RoundToInt(Mathf.Repeat(now.normalizedTime, 1f) * 100f) + "%";
        return "";
    }

    // ---------------- The moves two make together
    private void DrawSyncs(Transform player)
    {
        CombatDirector director = CombatDirector.Current;
        if (director == null || player == null) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Sync moves", EditorStyles.boldLabel);
        FieldInfo own = Field(typeof(CombatDirector), "packMoves");
        if (own != null) own.SetValue(director, EditorGUILayout.Toggle(new GUIContent("Happen on their own", "Off: only the buttons below start one."), (bool)own.GetValue(director)));

        Row(5, row =>
        {
            foreach ((string label, string move, string needs, Func<BaseEnemy, BaseEnemy, bool> fits) in Syncs)
                if (row(label)) Sync(director, player, label, move, needs, fits);
        });
    }

    private void Sync(CombatDirector director, Transform player, string label, string move, string needs, Func<BaseEnemy, BaseEnemy, bool> fits)
    {
        if (Get<bool>(director, "_packRunning")) { _note = "A sync move is already under way."; return; }

        // The nearest pair to the player that fits it, with the picked enemy as one of them if it can be.
        var near = new List<BaseEnemy>();
        foreach (BaseEnemy enemy in FindObjectsByType<BaseEnemy>(FindObjectsSortMode.None))
            if (!enemy.IsDead() && Vector3.Distance(enemy.transform.position, player.position) <= SyncReach) near.Add(enemy);
        near.Sort((a, b) => Vector3.Distance(a.transform.position, player.position).CompareTo(Vector3.Distance(b.transform.position, player.position)));
        BaseEnemy first = null, second = null;
        foreach (bool withPicked in new[] { true, false })
            foreach (BaseEnemy a in near)
                foreach (BaseEnemy b in near)
                    if (first == null && a != b && fits(a, b) && (!withPicked || a == _enemy || b == _enemy)) { first = a; second = b; }
        if (first == null) { _note = label + " needs " + needs + ", switched on and within " + SyncReach + " m of the player."; return; }

        foreach (BaseEnemy one in new[] { first, second }) { Hold(one, false); Wake(one); }
        MethodInfo steps = typeof(BaseEnemy).GetMethod(move, BindingFlags.Public | BindingFlags.Static);
        MethodInfo run = Method(typeof(CombatDirector), "RunPack", 3);
        if (steps == null || run == null) { _note = label + " isn't in the game's code under the name this panel knows."; return; }
        var call = (Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator>)Delegate.CreateDelegate(typeof(Func<BaseEnemy, BaseEnemy, List<GameObject>, IEnumerator>), steps);
        director.StartCoroutine((IEnumerator)run.Invoke(director, new object[] { call, first, second }));
        _note = label + ": " + first.name + " and " + second.name + ". They finish what they're at first; it's dropped if either can't (a spinner that hasn't woken, a wall in the way).";
    }

    private static bool Brawler(BaseEnemy enemy) => enemy.Pack == BaseEnemy.PackKind.Brawler;

    // ---------------- Reaching into an enemy
    // Held: its own thinking is off and it stands where it is. Its animator, and the events its clips fire, go on.
    private static void Hold(BaseEnemy enemy, bool hold)
    {
        if (enemy.enabled == !hold) return;
        enemy.enabled = !hold;
        var agent = enemy.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isOnNavMesh) { agent.isStopped = hold; if (hold) { agent.velocity = Vector3.zero; agent.ResetPath(); } }
        if (!hold) { Animator animator = AnimatorOf(enemy); if (animator != null && animator.speed == 0f) animator.speed = 1f; }
    }

    // Awake, in the fight, off its cooldown and with its turn: so that what's asked of it next, it does.
    private static void Wake(BaseEnemy enemy)
    {
        foreach (string field in new[] { "isAware", "isEngaged", "hasOpenedWithCharge" }) Set(enemy, field, true);
        Set(enemy, "attackCooldownTimer", 0f);
        enemy.HasAttackToken = true;

        CombatDirector director = CombatDirector.Current;
        if (director != null && Field(typeof(CombatDirector), "_members")?.GetValue(director) is IDictionary members && members.Contains(enemy))
            Field(members[enemy].GetType(), "grantTime")?.SetValue(members[enemy], -100f); // no wait before its first swing
    }

    private void Wound(BaseEnemy enemy)
    {
        float full = Get<float>(enemy, "maxHealth");
        enemy.TakeDamage(Mathf.Min(full * 0.4f, enemy.currentHealth - 1f));
        _note = enemy.name + " is at " + Mathf.RoundToInt(enemy.GetHealthPercentage() * 100f) + "% of its health.";
    }

    // Out of whatever it's in the middle of.
    private static void Free(BaseEnemy enemy)
    {
        foreach (string field in new[] { "isAttacking", "isCharging", "isInHitStun", "isStunned" }) Set(enemy, field, false);
        Set(enemy, "attackCooldownTimer", 0f);
    }

    // In the middle of something: a move asked for now would be refused by the enemy, or would cut that one short.
    private bool Busy(BaseEnemy enemy)
    {
        string doing = enemy.InPackMove ? "in a sync move" : Get<bool>(enemy, "isAttacking") ? "attacking" : Get<bool>(enemy, "isCharging") ? "charging"
            : Get<bool>(enemy, "isStunned") ? "stunned" : Get<bool>(enemy, "isInHitStun") ? "flinching" : enemy.Evading ? "sidestepping" : null;
        if (doing == null) return false;
        _note = enemy.name + " is still " + doing + ". Wait for it to finish, or press Cut its move short.";
        return true;
    }

    private static Animator AnimatorOf(BaseEnemy enemy)
    {
        Animator animator = Get<Animator>(enemy, "animator");
        return animator != null ? animator : enemy.GetComponentInChildren<Animator>();
    }

    private static FieldInfo Field(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Own);
            if (field != null) return field;
        }
        return null;
    }

    private static MethodInfo Method(Type type, string name, int arguments = 0)
    {
        for (; type != null; type = type.BaseType)
            foreach (MethodInfo method in type.GetMethods(Own))
                if (method.Name == name && method.GetParameters().Length == arguments) return method;
        return null;
    }

    private static T Get<T>(object of, string field) => Field(of.GetType(), field)?.GetValue(of) is T value ? value : default;
    private static void Set(object of, string field, object value) => Field(of.GetType(), field)?.SetValue(of, value);

    // Buttons, so many to a line: the callback is handed what draws one and says whether it was pressed.
    private static void Row(int perLine, Action<Func<string, bool>> draw)
    {
        int count = 0;
        EditorGUILayout.BeginHorizontal();
        draw(label =>
        {
            if (count > 0 && count % perLine == 0) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); }
            count++;
            return GUILayout.Button(label);
        });
        EditorGUILayout.EndHorizontal();
    }
}
