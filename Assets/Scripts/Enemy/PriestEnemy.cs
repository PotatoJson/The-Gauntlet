using UnityEngine;

/// <summary>
/// The fallen priest. It never attacks: it picks the worst hurt of the others near it and mends them down a beam from
/// its crozier, standing rooted for as long as it does. Any blow breaks the beam, and it is a while before it can raise
/// it again; so does the one it's mending getting too far off, or behind a wall. It can't mend a boss, another priest
/// or a bomb rat. With no one to mend it keeps near the others and off the player (SupportEnemy).
/// The beam and its lights are the Foe_Mend* effects (GauntletFxBuilder); its clips, animator and prefab are built by
/// EnemyMoveBuilder (Tools > Enemies > Build Fallen Priest).
/// </summary>
public class PriestEnemy : SupportEnemy
{
    protected override string HurtEvent => "event:/Foes/Priest_Hurt";
    protected override string DeathEvent => "event:/Foes/Priest_Death";
    private const string RaiseSound = "event:/Foes/Priest_Raise", MendSound = "event:/Foes/Priest_Mend", SnapSound = "event:/Foes/Priest_Snap";

    [Header("Mending")]
    [Tooltip("The share of the other's full health it gives back each second.")]
    [SerializeField] private float mendPerSecond = 0.08f;
    [Tooltip("Only those below this share of their health are mended.")]
    [SerializeField, Range(0f, 1f)] private float mendBelow = 0.85f;
    [Tooltip("Its reach. It walks to well inside this before it begins: they move about as they fight.")]
    [SerializeField] private float mendRange = 12f;
    [Tooltip("The beam snaps if the one it's on gets this far off.")]
    [SerializeField] private float breakRange = 17f;
    [Tooltip("Seconds from raising the crozier to the beam taking hold.")]
    [SerializeField] private float windUp = 0.8f;
    [Tooltip("Seconds before it can mend again, after a blow broke the beam.")]
    [SerializeField] private float brokenRest = 3.5f;
    [Tooltip("Seconds before it can mend again, after the beam ended any other way.")]
    [SerializeField] private float endedRest = 1.2f;
    [Tooltip("Where the beam leaves the crozier.")]
    [SerializeField] private Transform mendPoint;

    private static readonly int AnimMending = Animator.StringToHash("Mending");

    private BaseEnemy _mending;
    private EnemyHealthBar _bar;
    private GameObject _beam, _glow, _motes;
    private LineRenderer[] _lines;
    private float _holdAt, _nextMend, _nextSight;
    private FMOD.Studio.EventInstance _hum; // the beam's sound, for as long as it's up
    private bool _humming;

    /// <summary>The one on its beam, if any.</summary>
    public BaseEnemy Mending => _mending;

    protected override Transform Busy => _mending != null ? _mending.transform : null;

    private Vector3 From => mendPoint != null ? mendPoint.position : transform.position + Vector3.up * 2.2f;
    // (A collider that's switched off, as some moves do, has no bounds to go by.)
    private static Vector3 Heart(BaseEnemy of) => of.TryGetComponent(out Collider body) && body.enabled ? body.bounds.center : of.transform.position + Vector3.up * 1.1f;
    private static bool Mendable(BaseEnemy other) => Living(other) && !(other is PriestEnemy || other is DemonBoss || other is HellLord || other is InkShadow);

    protected override void Tick()
    {
        if (_mending == null) return;
        if (isStunned || isInHitStun || !isAttacking) End(true);
        else Mend();
    }

    protected override void ContinueCombat()
    {
        if (isStunned || isInHitStun || _mending != null) return;

        Look();
        BaseEnemy worst = Time.time >= _nextMend ? Worst() : null;
        if (worst == null) { Idle(); return; }

        if (Vector3.Distance(transform.position, worst.transform.position) <= mendRange * 0.75f && SeesPoint(Heart(worst))) Begin(worst);
        else Walk(worst.transform.position);
    }

    private BaseEnemy Worst()
    {
        BaseEnemy worst = null;
        float least = mendBelow;
        foreach (BaseEnemy other in Others)
        {
            if (!Mendable(other)) continue;
            float share = other.GetHealthPercentage();
            if (share < least) { least = share; worst = other; }
        }
        return worst;
    }

    // ---------------- The beam
    private void Begin(BaseEnemy hurt)
    {
        _mending = hurt;
        _bar = hurt.GetComponentInChildren<EnemyHealthBar>();
        _holdAt = Time.time + windUp;
        isAttacking = true; // rooted, and a blow that staggers it clears this
        Stand();
        animator?.SetBool(AnimMending, true);
        _glow = FoeFx.Play("Foe_MendGlow", From, mendPoint != null ? mendPoint : transform);
        PlaySound(RaiseSound);
    }

    private void Mend()
    {
        BaseEnemy other = _mending;
        if (!Mendable(other) || Vector3.Distance(transform.position, other.transform.position) > breakRange) { End(false); return; }
        Vector3 heart = Heart(other);
        if (Time.time >= _nextSight)
        {
            _nextSight = Time.time + 0.25f;
            if (!SeesPoint(heart)) { End(false); return; }
        }

        Stand();
        if (Time.time < _holdAt) return;

        if (_beam == null)
        {
            _beam = FoeFx.Play("Foe_MendBeam", From);
            _lines = _beam != null ? _beam.GetComponentsInChildren<LineRenderer>() : null;
            _motes = FoeFx.Play("Foe_MendMotes", other.transform.position, other.transform);
            _hum = FMODUnity.RuntimeManager.CreateInstance(MendSound);
            FMODUnity.RuntimeManager.AttachInstanceToGameObject(_hum, gameObject);
            _hum.start();
            _humming = true;
        }
        if (_lines != null)
            foreach (LineRenderer line in _lines) { line.SetPosition(0, From); line.SetPosition(1, heart); }

        other.Mend(mendPerSecond * Time.deltaTime);
        if (_bar != null) _bar.ShowHealthBar();
        if (other.GetHealthPercentage() >= 0.999f) End(false);
    }

    private void End(bool broken)
    {
        if (_mending == null) return;
        _mending = null;
        isAttacking = false;
        animator?.SetBool(AnimMending, false);
        if (broken && _beam != null) { FoeFx.Play("Foe_MendSnap", From); PlaySound(SnapSound); }
        if (_humming)
        {
            _humming = false;
            _hum.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            _hum.release();
        }
        if (_beam != null) Destroy(_beam);
        FoeFx.Fade(_glow);
        FoeFx.Fade(_motes);
        _beam = _glow = _motes = null;
        _lines = null;
        _nextMend = Time.time + (broken ? brokenRest : endedRest);
        if (!IsDead() && !isStunned && !isInHitStun && navAgent.isOnNavMesh) navAgent.isStopped = false;
    }

    // A blow breaks it whether or not it staggers the priest (so soon after one stagger it wouldn't).
    public override void TakeDamage(float damage)
    {
        bool blow = _mending != null && !IsDotTick;
        base.TakeDamage(damage);
        if (blow) End(true);
    }

    protected override void Die()
    {
        End(true);
        base.Die();
    }

    private void OnDisable() => End(true);
}
