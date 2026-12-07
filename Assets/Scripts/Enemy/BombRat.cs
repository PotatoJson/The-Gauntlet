using UnityEngine;

/// <summary>
/// A summoner's bomb rat: out of the cage with a lit fuse, straight at the player as fast as it can go. Within reach
/// of them (or when the fuse runs down) it stops, swells for a moment with the floor marked round it, and blows:
/// that hurts the player, the other enemies in it, and sets off any other rat. One blow of any kind kills it, and then
/// the bomb just goes out; so it does when the summoner that called it dies.
/// It is an enemy only so that the player's blows and skills land on it: it gives nothing for being killed, isn't
/// counted as a kill, takes no turn among the melee enemies and is never mended.
/// </summary>
public class BombRat : BaseEnemy
{
    protected override bool UsesAttackTokens => false;
    protected override bool CanBeAlerted => false;

    [Header("Bomb")]
    [SerializeField] private float runSpeed = 7.5f;
    [Tooltip("Seconds from coming out to going off by itself.")]
    [SerializeField] private float fuseSeconds = 7f;
    [Tooltip("This near the player, it stops and swells.")]
    [SerializeField] private float armDistance = 2f;
    [Tooltip("Seconds it swells for before it blows: the time there is to get clear.")]
    [SerializeField] private float armSeconds = 0.6f;
    [SerializeField] private float blastRadius = 2.6f;
    [SerializeField] private float blastDamage = 18f;
    [SerializeField] private int blastPoise = 20;
    [Tooltip("What the blast does to other enemies caught in it.")]
    [SerializeField] private float blastToEnemies = 30f;
    [Tooltip("The bomb on its back (the Rat-Bomb prefab): what swells and heats.")]
    [SerializeField] private Transform bomb;
    [Tooltip("The tip of its fuse: where it burns.")]
    [SerializeField] private Transform fuse;

    private const string BlastSound = "event:/Foes/Rat_Blast", FuseSound = "event:/Foes/Rat_Fuse", FizzleSound = "event:/Foes/Rat_Fizzle";
    private static readonly int AnimArm = Animator.StringToHash("Arm");

    private float _goesOffAt, _blowAt = -1f;
    private bool _over;
    private GameObject _fuse, _mark;
    private Vector3 _bombSize;
    private FMOD.Studio.EventInstance _hiss; // the fuse, for as long as it burns
    private bool _hissing;
    private Renderer _shell;
    private MaterialPropertyBlock _heat;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    // Its texture is tinted by this: well past white, the iron itself comes up a dull orange and its cracks blaze.
    private static readonly Color Hot = new Color(4.5f, 1.5f, 0.35f);
    private Color _cold = Color.white;

    private Vector3 Bomb => bomb != null ? bomb.position : transform.position + Vector3.up * 0.4f;

    protected override void Start()
    {
        base.Start();
        isAware = isEngaged = hasOpenedWithCharge = true;
        _goesOffAt = Time.time + fuseSeconds;
        navAgent.speed = runSpeed;
        navAgent.updateRotation = true; // it runs the way it faces; it's never stood facing the player
        if (navAgent.isOnNavMesh) navAgent.isStopped = false;
        Transform lit = fuse != null ? fuse : bomb != null ? bomb : transform;
        _fuse = FoeFx.Play("Foe_Fuse", fuse != null ? fuse.position : Bomb, lit);
        _hiss = FMODUnity.RuntimeManager.CreateInstance(FuseSound);
        FMODUnity.RuntimeManager.AttachInstanceToGameObject(_hiss, gameObject);
        _hiss.start();
        _hissing = true;
        if (bomb != null)
        {
            _bombSize = bomb.localScale;
            _shell = bomb.GetComponentInChildren<Renderer>();
            if (_shell != null && _shell.sharedMaterial.HasProperty(BaseColor)) _cold = _shell.sharedMaterial.GetColor(BaseColor);
            _heat = new MaterialPropertyBlock();
        }
    }

    // Its whole life is this: none of the base's noticing, turn-taking or reeling applies to it.
    protected override void Update()
    {
        if (_over || IsDead()) return;

        if (_blowAt >= 0f)
        {
            // The bomb swells and glows as it's about to go: the last warning there is.
            float near = Mathf.Clamp01(1f - (_blowAt - Time.time) / Mathf.Max(0.05f, armSeconds));
            if (bomb != null) bomb.localScale = _bombSize * Mathf.Lerp(1f, 1.6f, near);
            if (_shell != null)
            {
                _heat.SetColor(BaseColor, Color.Lerp(_cold, Hot, near * near));
                _shell.SetPropertyBlock(_heat);
            }
            if (Time.time >= _blowAt) Blow();
            return;
        }

        animator?.SetFloat(AnimSpeed, navAgent.velocity.magnitude);
        if (player == null) return;
        Vector3 to = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
        if (to.magnitude <= armDistance || Time.time >= _goesOffAt) { Arm(armSeconds); return; }
        if (navAgent.isOnNavMesh && (navAgent.destination - player.position).sqrMagnitude > 0.25f) navAgent.SetDestination(player.position);
    }

    private void Arm(float seconds)
    {
        if (_over || _blowAt >= 0f) return;
        _blowAt = Time.time + seconds;
        if (navAgent.isOnNavMesh) { navAgent.isStopped = true; navAgent.velocity = Vector3.zero; }
        animator?.SetTrigger(AnimArm);

        // The floor marked where the blast will reach, closing in over as long as there is.
        _mark = FoeFx.Play("Foe_Mark", transform.position, scale: blastRadius);
        if (_mark != null)
            foreach (ParticleSystem system in _mark.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = system.main;
                main.simulationSpeed = 1f / Mathf.Max(0.05f, seconds);
            }
    }

    /// <summary>Caught in another's blast: it goes off too, a moment after.</summary>
    public void SetOff() => Arm(0.15f);

    private void Blow()
    {
        Vector3 at = transform.position;
        FoeFx.Play("Foe_Blast", at, scale: blastRadius / 2f); // it's drawn two metres in radius
        FMODUnity.RuntimeManager.PlayOneShot(BlastSound, at);

        if (player != null && playerHealth != null && Vector3.ProjectOnPlane(player.position - at, Vector3.up).magnitude <= blastRadius
            && Mathf.Abs(player.position.y - at.y) < 2.5f)
            playerHealth.TakeDamage(blastDamage, blastPoise, gameObject);

        foreach (BaseEnemy other in FindObjectsByType<BaseEnemy>(FindObjectsSortMode.None))
        {
            if (other == this || other.IsDead() || Vector3.Distance(other.transform.position, at) > blastRadius) continue;
            if (other is BombRat rat) { rat.SetOff(); continue; }
            other.StruckFrom(other.transform.position - at, true);
            other.TakeDamage(blastToEnemies);
        }
        Out(false);
    }

    /// <summary>The fuse out and the rat dead, with no blast: its summoner has died.</summary>
    public void Fizzle()
    {
        if (!_over) Out(true);
    }

    // Killed by a blow: the same. (And none of what a death owes the rest of the game: no xp, no kill counted.)
    protected override void Die()
    {
        if (!_over) Out(true);
    }

    private void Out(bool fizzled)
    {
        _over = true;
        currentHealth = 0f;
        FoeFx.Fade(_fuse);
        if (_hissing)
        {
            _hissing = false;
            _hiss.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            _hiss.release();
        }
        if (_mark != null) Destroy(_mark);
        if (navAgent.enabled)
        {
            if (navAgent.isOnNavMesh) navAgent.isStopped = true;
            navAgent.enabled = false;
        }
        CombatDirector.Current?.Unregister(this);
        gameObject.layer = LayerMask.NameToLayer("Default");
        if (TryGetComponent(out Collider body)) body.enabled = false;

        if (fizzled)
        {
            FoeFx.Play("Foe_Fizzle", Bomb);
            FMODUnity.RuntimeManager.PlayOneShot(FizzleSound, transform.position);
            animator?.SetTrigger(AnimDie);
            if (TryGetComponent(out DissolveExample.DissolveChilds dissolve)) dissolve.StartDissolve();
            else Destroy(gameObject, 2f);
        }
        else Destroy(gameObject);
        enabled = false;
    }

    // Taken away with the scene, say, and not by any of the ways above: the fuse's sound mustn't be left running.
    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (!_hissing) return;
        _hissing = false;
        _hiss.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
        _hiss.release();
    }
}
