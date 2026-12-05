using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Comet gauntlet's running attack: a dash through whatever's in the way, hitting each enemy once, then two seconds
/// before the next (till then it's the usual running punch). Its element changes the dash: Fire leaves a burning trail,
/// Ice a mirage that dashes the same way after him, Wind can be held and steered (shoving what's in front along and
/// dragging in what's ahead), Earth goes in behind a wall that knocks enemies back, and Lightning dashes again and again
/// while the button's held.
/// </summary>
public partial class PlayerCombat
{
    [Header("Comet Gauntlet")]
    [Tooltip("Loop: behind him as he dashes. Burst: on each enemy struck. Extra: Fire's trail, Ice's mirage, Earth's wall")]
    [SerializeField] private ElementFx[] _cometFx;
    [Tooltip("The ring by the hand, counting down to the next dash")]
    [SerializeField] private HandCooldownRing _cooldownRingPrefab;
    private HandCooldownRing _cooldownRing;
    private Renderer[] _bodyRenderers;
    private const float DashDistance = 6f, DashSeconds = 0.22f, DashRadius = 1.3f;
    private const float DashDamage = 1.4f, DashStamina = 18f, DashRecover = 0.22f;
    private const float DashCooldown = 2f;                                                // from a dash's end (a held chain of them is one)
    private const float FireTrailSeconds = 3f, FireTrailTick = 0.5f, FireTrailShare = 0.2f, FireTrailWidth = 1.3f, FireTrailGap = 1.2f;
    private const float MirageShare = 0.5f, MirageDelay = 0.25f;                          // of his own blow; and how long after he's stopped it sets off
    private const float WindHoldSeconds = 1.6f, WindHoldStamina = 35f, WindHoldSpeed = 0.38f; // longest hold; a second; of the dash's speed
    private const float WindTurn = 300f;                                                  // degrees a second, steering it
    private const float WindDrawRadius = 4f, WindDrawSpeed = 7f;
    private const float WallShove = 3.5f, WallStun = 0.7f;
    private const float ChainGap = 0.28f;                                                 // Lightning: between one dash and the next

    private bool _dashing, _dashShielded;
    private float _dashReadyAt;

    /// <summary>A running attack with this hand: true if a Comet gauntlet took it (dashed, or had no stamina to).</summary>
    private bool TryCometDash(bool right)
    {
        if (StyleOf(right) != GauntletStyle.Comet) return false;
        if (_dashing) return true;
        if (PlayerClock.time < _dashReadyAt) return false; // not ready again: the usual running punch
        ConsumeBuffer();
        if (PayForDash()) StartCoroutine(CometDash(right));
        return true;
    }

    private bool PayForDash()
    {
        if (!_stateManager.IsInCombat) return true;
        if (!_staminaScript.HasEnoughStamina(DashStamina)) return false;
        _staminaScript.ConsumeStamina(DashStamina);
        return true;
    }

    private IEnumerator CometDash(bool right)
    {
        _dashing = true;
        RunTimeGauntlet gauntlet = GauntletOf(right);
        ElementType element = gauntlet.Element;
        ElementFx fx = Fx(_cometFx, element);
        Hand hand = HandOf(right);
        CharacterController body = GetComponent<CharacterController>();
        var struck = new HashSet<BaseEnemy>();
        float damage = _statsManager.DamageOf(right) * DashDamage * StyleDamage(GauntletStyle.Comet); // as fast as he was going in

        _currentAttackNode = null;
        _stateManager.CarryMomentum = false;
        _stateManager.CanCancelAttack = false;
        _stateManager.SetPlayerState(PlayerState.Attacking);
        _comboQueued = true; // nothing else may end this

        while (true)
        {
            Vector3 dir = DashWay(transform.forward);
            transform.rotation = Quaternion.LookRotation(dir);
            _animator.CrossFadeInFixedTime("Comet_Dash_" + (right ? "R" : "L"), 0.05f, 0, 0f);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Comet_Dash", transform.position);
            GameObject trail = Spawn(fx.Loop, transform.position, 1f, transform);
            if (trail != null) trail.transform.rotation = transform.rotation;
            GameObject wall = element == ElementType.Earth ? Spawn(fx.Extra, transform.position, 1f, transform) : null;
            if (wall != null) wall.transform.rotation = transform.rotation;
            _dashShielded = element == ElementType.Earth;
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(dir, 0.1f);
            bool unseen = element == ElementType.Wind || element == ElementType.Lightning; // gone, but for what he leaves behind him: it reads as faster
            if (unseen) ShowBody(false);

            Vector3 from = transform.position;
            struck.Clear();
            float speed = DashDistance / DashSeconds;
            for (float t = 0f; Hooked(); t += PlayerClock.deltaTime)
            {
                bool held = t >= DashSeconds;
                if (held)
                {
                    // Wind: on for as long as it's held and there's the stamina, slower, and steered.
                    float drain = WindHoldStamina * PlayerClock.deltaTime;
                    if (element != ElementType.Wind || !hand.Down || t > WindHoldSeconds || !_staminaScript.HasEnoughStamina(drain)) break;
                    _staminaScript.ConsumeStamina(drain);
                }
                if (element == ElementType.Wind)
                {
                    dir = Vector3.RotateTowards(dir, DashWay(dir), WindTurn * Mathf.Deg2Rad * PlayerClock.deltaTime, 0f);
                    transform.rotation = Quaternion.LookRotation(dir);
                }
                Vector3 step = dir * (speed * (held ? WindHoldSpeed : 1f) * PlayerClock.deltaTime);

                foreach (BaseEnemy enemy in EnemiesAround(transform.position + dir * 0.6f, DashRadius))
                {
                    if (struck.Add(enemy)) _dashHits.Add(enemy);
                    // Wind: whatever's in the way goes with him, so it never stops him.
                    if (element == ElementType.Wind && !IsBoss(enemy) && Vector3.Dot(enemy.transform.position - transform.position, dir) > 0f) Drag(enemy, step);
                }
                foreach (BaseEnemy enemy in _dashHits) DashHit(enemy, damage, right, dir, element, fx);
                _dashHits.Clear();
                body.Move(step + Vector3.down * (4f * PlayerClock.deltaTime));

                if (element == ElementType.Wind)
                    foreach (BaseEnemy enemy in EnemiesAround(transform.position + dir * 3f, WindDrawRadius))
                    {
                        Vector3 to = Vector3.ProjectOnPlane(transform.position + dir * 1.2f - enemy.transform.position, Vector3.up);
                        if (!IsBoss(enemy) && !struck.Contains(enemy) && to.magnitude > 0.3f)
                            Drag(enemy, to.normalized * (WindDrawSpeed * PlayerClock.deltaTime / Mathf.Max(0.5f, enemy.weight)));
                    }
                yield return null;
            }

            _dashShielded = false;
            if (unseen) ShowBody(true);
            Fade(trail);
            Fade(wall);
            if (element == ElementType.Fire) StartCoroutine(FireTrail(from, transform.position, _statsManager.DamageOf(right) * FireTrailShare, fx.Extra));
            if (element == ElementType.Ice) StartCoroutine(Mirage(from, transform.position, damage * MirageShare, fx));

            // Lightning: again, a moment later, for as long as it's held.
            if (element != ElementType.Lightning || !hand.Down) break;
            for (float t = 0f; t < ChainGap && Hooked(); t += PlayerClock.deltaTime) yield return null;
            if (!hand.Down || !Hooked() || !PayForDash()) break;
        }

        if (element != ElementType.Lightning) // Lightning's only limit is stamina
        {
            _dashReadyAt = PlayerClock.time + DashCooldown;
            if (_cooldownRing == null && _cooldownRingPrefab != null) _cooldownRing = Instantiate(_cooldownRingPrefab);
            if (_cooldownRing != null)
                _cooldownRing.Run(_animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand), transform, right, DashCooldown,
                    element == ElementType.Physical ? gauntlet.BaseGauntlet.TrimColour : PlayerBow.Colour(element));
        }
        for (float t = 0f; t < DashRecover && Hooked(); t += PlayerClock.deltaTime) yield return null;
        _dashing = false;
        if (_currentAttackNode == null)
        {
            _comboQueued = _canCombo = false;
            _stateManager.CanCancelAttack = false;
            if (_stateManager.GetCurrentState() == PlayerState.Attacking) _stateManager.SetPlayerState(PlayerState.Idle);
        }
    }

    // The way the stick's held, or (with none) the way given.
    private Vector3 DashWay(Vector3 otherwise)
    {
        Vector3 way = Vector3.ProjectOnPlane(_stateManager.MoveDirectionIntent, Vector3.up);
        return way.sqrMagnitude > 0.01f ? way.normalized : otherwise;
    }

    private readonly List<BaseEnemy> _dashHits = new List<BaseEnemy>(); // (hitting one may look round for others: not while looking round)

    private void DashHit(BaseEnemy enemy, float damage, bool right, Vector3 dir, ElementType element, ElementFx fx)
    {
        enemy.TakeDamage(damage);
        ElementReactions.OnHit(right ? _rightHitbox : _leftHitbox, element, PassiveFor(right), enemy, damage, 1f);
        Spawn(fx.Burst, Mid(enemy));
        FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Comet_Hit", enemy.transform.position);
        Feel(enemy, HitStrength.Heavy);
        HitFeel.SlowBeat(0.4f, 0.04f, 0.08f);
        if (enemy.IsDead() || element != ElementType.Earth || IsBoss(enemy)) return;
        enemy.ApplyStun(WallStun);
        enemy.StartCoroutine(Shove(enemy, dir * WallShove / Mathf.Max(0.5f, enemy.weight), 0.2f));
    }

    // Ice: a mirage of him, making the same dash a moment after his, and striking what it passes.
    private IEnumerator Mirage(Vector3 from, Vector3 to, float damage, ElementFx fx)
    {
        yield return new WaitForSeconds(MirageDelay);
        if (to == from) yield break;
        GameObject mirage = Spawn(fx.Extra, from);
        if (mirage != null) mirage.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(to - from, Vector3.up).normalized);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Comet_Dash", from);
        var struck = new HashSet<BaseEnemy>();
        for (float t = 0f; t < DashSeconds; t += Time.deltaTime)
        {
            Vector3 at = Vector3.Lerp(from, to, t / DashSeconds);
            if (mirage != null) mirage.transform.position = at;
            foreach (BaseEnemy enemy in EnemiesAround(at, DashRadius))
                if (struck.Add(enemy)) _mirageHits.Add(enemy);
            foreach (BaseEnemy enemy in _mirageHits)
            {
                enemy.TakeDamage(damage);
                Feel(enemy, HitStrength.Light);
                Spawn(fx.Burst, Mid(enemy));
                FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Comet_Hit", enemy.transform.position);
            }
            _mirageHits.Clear();
            yield return null;
        }
        Fade(mirage);
    }

    private readonly List<BaseEnemy> _mirageHits = new List<BaseEnemy>();

    // Fire: the ground he crossed burns for a while.
    private IEnumerator FireTrail(Vector3 from, Vector3 to, float tickDamage, GameObject patch)
    {
        float length = Vector3.Distance(from, to);
        for (float along = 0f; along <= length; along += FireTrailGap)
            Spawn(patch, EnemyFx.FloorUnder(Vector3.Lerp(from, to, length > 0f ? along / length : 0f)));

        Vector3 line = to - from;
        for (float t = 0f; t < FireTrailSeconds; t += FireTrailTick)
        {
            yield return new WaitForSeconds(FireTrailTick);
            foreach (BaseEnemy enemy in EnemiesAround((from + to) * 0.5f, length * 0.5f + FireTrailWidth))
            {
                float share = line.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(enemy.transform.position - from, line) / line.sqrMagnitude) : 0f;
                Vector3 off = Vector3.ProjectOnPlane(enemy.transform.position - (from + line * share), Vector3.up);
                if (off.magnitude <= FireTrailWidth) Sear(enemy, tickDamage);
            }
        }
    }

    // An effect that's done: let go of, and left to die down.
    private static void Fade(GameObject fx)
    {
        if (fx == null) return;
        fx.transform.SetParent(null);
        foreach (ParticleSystem system in fx.GetComponentsInChildren<ParticleSystem>()) system.Stop();
        Destroy(fx, 1.5f);
    }

    // His body and what he wears, shown or not (never the effects on him).
    private void ShowBody(bool shown)
    {
        if (_bodyRenderers == null)
        {
            var found = new List<Renderer>();
            foreach (Renderer renderer in _animator.GetComponentsInChildren<Renderer>())
                if (renderer is SkinnedMeshRenderer || renderer is MeshRenderer) found.Add(renderer);
            _bodyRenderers = found.ToArray();
        }
        foreach (Renderer renderer in _bodyRenderers)
            if (renderer != null) renderer.forceRenderingOff = !shown; // (not enabled: whatever else turns one off keeps its say)
    }
}
