using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The gauntlets that change only the hand they're on (<see cref="GauntletStyle"/>): Siege, Tether, Conduit, Comet and
/// Bloodbound. Guard and Swift live in PlayerGuard and the rest of PlayerCombat.
/// </summary>
public partial class PlayerCombat
{
    // Siege: every press charges, which nothing breaks; a strong enough one sends out a shockwave.
    private const float SiegeChargeScale = 1.4f;  // longer to reach full, for more
    private const float SiegeWaveAt = 0.6f;       // of a full charge
    private const float SiegeWaveShare = 0.4f;    // of the punch, to everything in the wave
    private const float SiegeChargeBonus = 0.75f; // a full charge adds this much (a plain heavy adds 0.5): 100 at base one-shot the first level
    private const float SiegeWaveRadius = 2.5f, SiegeWaveGrowth = 2f;

    // Conduit: weaker punches, mana back on each hit (HitboxController), and its skill goes off twice.
    private const float ConduitDamage = 0.75f;
    private const float ConduitEchoDelay = 0.15f;

    // Comet: as hard as the player was just moving, from standing to a sprint.
    private const float CometSlow = 0.6f, CometFast = 1.7f;
    private const float CometDecay = 6f; // how quickly the speed it remembers runs down, metres a second per second
    private float _cometSpeed;

    // Bloodbound: health for stamina, harder the lower it is (and healing on hits, HitboxController).
    private const float BloodPerStamina = 0.4f; // a punch costs 2.4 health and a landed one heals 2.5 (BloodHeal): even when it lands, a loss when it misses
    private const float BloodRage = 0.6f; // more, at no health left

    private void TickStyles()
    {
        if (_stateManager.GetCurrentState() != PlayerState.Attacking)
        {
            Vector3 v = _movement.Velocity;
            v.y = 0f;
            _cometSpeed = Mathf.Max(v.magnitude, _cometSpeed - CometDecay * PlayerClock.deltaTime);
        }
        else _cometSpeed = Mathf.Max(0f, _cometSpeed - CometDecay * PlayerClock.deltaTime);
        TickSiege();
        TickTether();
        TickBlood();
    }

    private float StyleDamage(GauntletStyle style)
    {
        switch (style)
        {
            case GauntletStyle.Conduit: return ConduitDamage;
            case GauntletStyle.Comet: return Mathf.Lerp(CometSlow, CometFast, Mathf.InverseLerp(0f, _movement.sprintSpeed, _cometSpeed));
            case GauntletStyle.Bloodbound: return (1f + BloodRage * (1f - Mathf.Clamp01(_healthScript.HealthPercentage))) * (Berserk ? BerserkDamage : 1f);
            default: return 1f;
        }
    }

    private void SiegeShockwave(RunTimeGauntlet gauntlet, int damage)
    {
        if (_currentAttackType != CombatInput.Heavy || _swingCharge < SiegeWaveAt) return;
        float radius = SiegeWaveRadius + SiegeWaveGrowth * _swingCharge;
        if (gauntlet.Element == ElementType.Physical)
            StyleAttunement.Burst(_healthScript, transform.position + transform.forward * 1.6f, radius, gauntlet.Element, 1, damage * SiegeWaveShare, this);
        else SiegeRelease(gauntlet.Element, radius, damage * SiegeWaveShare);
        if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(transform.forward, 0.2f);
        HitFeel.Rumble(0.6f, 0.8f, 0.18f);
    }

    // ---- Siege, with an element: a field round the player while it charges, and its own wave at the end.
    [System.Serializable]
    public struct ElementFx { public ElementType Element; public GameObject Loop, Burst, Extra; }

    [Header("Siege Gauntlet")]
    [SerializeField] private ElementFx[] _siegeFx;
    [SerializeField] private GameObject _siegeShieldFx, _siegeShieldBreakFx;
    private const float SiegeFieldRadius = 4f;   // the prefabs are drawn this wide
    private const float SiegeTickSeconds = 0.6f; // Fire's pulse and Lightning's zap; the Fire field's ring keeps this time too
    private const float SiegeTickShare = 0.15f;  // of the hand's damage, a tick
    private const float SiegeIceSlow = 0.5f;
    private const float SiegeWindPull = 1.6f, SiegeWindStop = 1.5f; // metres a second, and how near it stops
    private const float SiegeEarthTaken = 0.6f, SiegeEarthReflect = 0.3f;
    private const float SiegeZapStun = 0.25f;
    private const float SiegeWindShove = 3.5f, SiegeQuakeStun = 1.2f, SiegeShieldSeconds = 8f;
    private const int StormStrikes = 3;
    private const float StormGap = 0.3f, StormShare = 0.5f; // each strike, of the wave

    private GameObject _siegeField, _siegeShield;
    private bool _siegeFieldOn;
    private float _siegeTick;
    private List<BaseEnemy> _siegeSlowed = new List<BaseEnemy>(), _siegeInside = new List<BaseEnemy>();

    private static ElementFx Fx(ElementFx[] set, ElementType element)
    {
        if (set != null) foreach (ElementFx fx in set) if (fx.Element == element) return fx;
        return default;
    }

    private static bool IsBoss(BaseEnemy enemy) => enemy is DemonBoss || enemy is HellLord || enemy is InkShadow;

    private static readonly HashSet<BaseEnemy> _around = new HashSet<BaseEnemy>();
    private static HashSet<BaseEnemy> EnemiesAround(Vector3 at, float radius)
    {
        _around.Clear();
        foreach (Collider hit in Physics.OverlapSphere(at, radius))
        {
            BaseEnemy enemy = hit.GetComponentInParent<BaseEnemy>();
            if (enemy != null && !enemy.IsDead()) _around.Add(enemy);
        }
        return _around;
    }

    // Through nextPosition: a hit enemy moves by root motion with the agent's own updates off, so Move() does nothing.
    private static void Drag(BaseEnemy enemy, Vector3 by)
    {
        if (!enemy.TryGetComponent(out UnityEngine.AI.NavMeshAgent agent) || !agent.isOnNavMesh) return;
        agent.nextPosition = enemy.transform.position + by;
        enemy.transform.position = agent.nextPosition;
    }

    private static IEnumerator Shove(BaseEnemy enemy, Vector3 by, float seconds)
    {
        for (float t = 0f; t < seconds && enemy != null && !enemy.IsDead(); t += Time.deltaTime)
        {
            Drag(enemy, by * (Time.deltaTime / seconds));
            yield return null;
        }
    }

    // The feel of a hit landing: the enemy caught for an instant and flashing, the camera nudged, the pad shaking.
    private static void Feel(BaseEnemy enemy, HitStrength strength) => HitFeel.EnemyHit(enemy, enemy.IsDead() ? HitStrength.Kill : strength);

    // Hurts without the flinch, as a burn's tick does (but felt, lightly).
    private static void Sear(BaseEnemy enemy, float damage)
    {
        BaseEnemy.IsDotTick = true;
        try { enemy.TakeDamage(damage); HitFeel.EnemyHit(enemy, enemy.IsDead() ? HitStrength.Kill : HitStrength.Light); }
        finally { BaseEnemy.IsDotTick = false; }
    }

    private static GameObject Spawn(GameObject prefab, Vector3 at, float scale = 1f, Transform under = null)
    {
        if (prefab == null) return null;
        GameObject fx = Instantiate(prefab, at, Quaternion.identity, under);
        fx.transform.localScale = prefab.transform.localScale * scale;
        return fx;
    }

    /// <summary>The element of the Siege hand now charging; Physical if there's none.</summary>
    private ElementType SiegeElement()
    {
        if (!_isCharging || _currentAttackNode == null) return ElementType.Physical;
        AttackPassive passive = CurrentPassive;
        return passive.Style == GauntletStyle.Siege ? passive.Element : ElementType.Physical;
    }

    private void TickSiege()
    {
        ElementType element = SiegeElement();
        if (element == ElementType.Physical) { EndSiegeField(); return; }

        if (!_siegeFieldOn)
        {
            _siegeFieldOn = true;
            _siegeField = Spawn(Fx(_siegeFx, element).Loop, EnemyFx.FloorUnder(transform.position), 1f, transform);
            _siegeTick = SiegeTickSeconds;
        }
        _siegeTick -= PlayerClock.deltaTime;
        bool tick = _siegeTick <= 0f;
        if (tick) _siegeTick += SiegeTickSeconds;
        float tickDamage = _statsManager.DamageOf(_currentAttackNode.StrikingHand == StrikeHand.Right) * SiegeTickShare;

        _siegeInside.Clear();
        foreach (BaseEnemy enemy in EnemiesAround(transform.position, SiegeFieldRadius))
        {
            bool boss = IsBoss(enemy);
            switch (element)
            {
                case ElementType.Ice:
                    // ponytail: overrides a frost stack's own slow while inside; share one multiplier stack if that matters
                    enemy.SetSpeedMultiplier(SiegeIceSlow);
                    _siegeInside.Add(enemy);
                    break;
                case ElementType.Wind:
                    Vector3 to = Vector3.ProjectOnPlane(transform.position - enemy.transform.position, Vector3.up);
                    if (!boss && to.magnitude > SiegeWindStop)
                        Drag(enemy, to.normalized * (SiegeWindPull * PlayerClock.deltaTime / Mathf.Max(0.5f, enemy.weight)));
                    break;
                case ElementType.Fire:
                    if (tick) Sear(enemy, tickDamage);
                    break;
                case ElementType.Lightning:
                    if (!tick) break;
                    Sear(enemy, tickDamage);
                    if (!boss && !enemy.IsDead()) enemy.ApplyStun(SiegeZapStun);
                    break;
            }
        }
        foreach (BaseEnemy was in _siegeSlowed)
            if (was != null && !_siegeInside.Contains(was)) was.ResetSpeedMultiplier();
        (_siegeSlowed, _siegeInside) = (_siegeInside, _siegeSlowed);
    }

    private void EndSiegeField()
    {
        if (!_siegeFieldOn) return;
        _siegeFieldOn = false;
        foreach (BaseEnemy was in _siegeSlowed) if (was != null) was.ResetSpeedMultiplier();
        _siegeSlowed.Clear();
        if (_siegeField == null) return;
        _siegeField.transform.SetParent(null);
        foreach (ParticleSystem system in _siegeField.GetComponentsInChildren<ParticleSystem>()) system.Stop();
        Destroy(_siegeField, 1.5f);
        _siegeField = null;
    }

    private void SiegeRelease(ElementType element, float radius, float damage)
    {
        Vector3 at = transform.position;
        Spawn(Fx(_siegeFx, element).Burst, EnemyFx.FloorUnder(at), radius / SiegeFieldRadius);
        FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Siege_" + element, at);
        StyleAttunement.Burst(_healthScript, at, radius, element, 1, damage, this, true);
        HitFeel.SlowBeat(0.35f, 0.05f, 0.12f);

        foreach (BaseEnemy enemy in EnemiesAround(at, radius))
        {
            Feel(enemy, HitStrength.Heavy);
            if (IsBoss(enemy)) continue;
            if (element == ElementType.Earth) enemy.ApplyStun(SiegeQuakeStun);
            else if (element == ElementType.Wind)
            {
                Vector3 away = Vector3.ProjectOnPlane(enemy.transform.position - at, Vector3.up).normalized;
                enemy.StartCoroutine(Shove(enemy, away * SiegeWindShove / Mathf.Max(0.5f, enemy.weight), 0.2f));
            }
        }
        if (element == ElementType.Lightning) StartCoroutine(Storm(at, radius, damage * StormShare));
        if (element == ElementType.Earth)
        {
            if (_siegeShield != null) Destroy(_siegeShield);
            _siegeShield = Spawn(_siegeShieldFx, transform.position, 1f, transform);
            if (_siegeShield != null) Destroy(_siegeShield, SiegeShieldSeconds);
        }
    }

    private IEnumerator Storm(Vector3 at, float radius, float damage)
    {
        for (int i = 0; i < StormStrikes; i++)
        {
            yield return new WaitForSeconds(StormGap);
            foreach (BaseEnemy enemy in EnemiesAround(at, radius))
            {
                Sear(enemy, damage);
                if (!IsBoss(enemy) && !enemy.IsDead()) enemy.ApplyStun(SiegeZapStun);
            }
        }
    }

    /// <summary>
    /// A hit coming in on an Earth Siege hand (PlayerHealth asks): its stone shield takes one whole, and breaks (true);
    /// while it charges, less gets through and some goes back.
    /// </summary>
    public bool StyleGuards(ref float damage, BaseEnemy attacker)
    {
        if (_dashShielded) return true; // behind a Comet dash's wall of earth
        if (_siegeShield != null)
        {
            Destroy(_siegeShield);
            _siegeShield = null;
            Spawn(_siegeShieldBreakFx, transform.position);
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(-transform.forward, 0.15f);
            HitFeel.Rumble(0.6f, 0.7f, 0.15f);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Siege_Shield_Break", transform.position);
            return true;
        }
        if (BloodGuards(ref damage, attacker)) return true;
        if (SiegeElement() != ElementType.Earth) return false;
        if (attacker != null && !attacker.IsDead()) Sear(attacker, damage * SiegeEarthReflect);
        damage *= SiegeEarthTaken;
        return false;
    }

    /// <summary>A Bloodbound hand's punch: paid in health. True if it was one.</summary>
    private bool PaysInBlood(AttackNode node)
    {
        if (node.StrikingHand == StrikeHand.Both || StyleOf(node.StrikingHand == StrikeHand.Right) != GauntletStyle.Bloodbound) return false;
        _healthScript.Spend(node.StaminaCost * BloodPerStamina);
        BloodSpent(node.StaminaCost * BloodPerStamina, GauntletOf(node.StrikingHand == StrikeHand.Right).Element);
        return true;
    }

    // ---- Conduit
    private bool _echoing;

    private void QueueConduitEcho()
    {
        RunTimeGauntlet gauntlet = _currentlyCastingGauntlet;
        if (_echoing || gauntlet == null || gauntlet.BaseGauntlet == null || gauntlet.BaseGauntlet.Style != GauntletStyle.Conduit) return;
        StartCoroutine(Echo(gauntlet, _currentSpawnPoint, _castingRight));
    }

    private IEnumerator Echo(RunTimeGauntlet gauntlet, Transform spawn, bool right)
    {
        yield return new WaitForSeconds(ConduitEchoDelay);
        if (_healthScript.IsDead || IsStaggered) yield break;

        // Whatever cast is under way keeps its own.
        RunTimeGauntlet wasGauntlet = _currentlyCastingGauntlet;
        Transform wasSpawn = _currentSpawnPoint;
        bool wasRight = _castingRight;
        _currentlyCastingGauntlet = gauntlet;
        _currentSpawnPoint = spawn;
        _castingRight = right;
        _echoing = true;
        ExecuteSkillSpawn();
        _echoing = false;
        _currentlyCastingGauntlet = wasGauntlet;
        _currentSpawnPoint = wasSpawn;
        _castingRight = wasRight;
    }

}
