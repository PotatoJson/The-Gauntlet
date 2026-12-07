using UnityEngine;

/// <summary>
/// The Bloodbound gauntlet's elements. Fire: its punches set him alight too, hits on enemies already suffering something
/// mend him over time, and low on health he goes berserk. Ice: the health spent freezes into a shell that takes one hit
/// and shatters. Earth: a hit taken comes on slowly, not all at once. Lightning: the health spent is stored, and let
/// loose every few hits. Wind: faster punches the lower his health.
/// </summary>
public partial class PlayerCombat
{
    [Header("Bloodbound Gauntlet")]
    [SerializeField] private GameObject _bloodBurnFx;
    [SerializeField] private GameObject _bloodBerserkFx, _bloodShellFx, _bloodShatterFx, _bloodStoneFx, _bloodSurgeFx;

    private const float BloodHeal = 0.1f;                              // of a hit, back as health (0.2 healed far more than a punch cost)
    // Fire
    private const float SelfBurnShare = 0.01f, SelfBurnSeconds = 4f;   // of his health a second, after a punch
    private const float MendShare = 0.015f, MendSeconds = 3f;          // of his health a second, for each thing the enemy struck is suffering
    private const float BerserkAt = 0.35f;                             // of his health
    private const float BerserkDamage = 1.25f, BerserkHealing = 0.5f;
    private const float BerserkRadius = 3f, BerserkTick = 0.5f, BerserkShare = 0.12f;
    // Ice
    private const float ShellAt = 8f;                                  // health spent
    private const float ShatterRadius = 3.5f;
    // Earth
    private const float StoneSeconds = 3f;
    // Lightning
    private const int SurgeHits = 4;
    private const float SurgePerHealth = 2.5f, SurgeRadius = 6f, SurgeHeal = 3f;
    private const int SurgeJumps = 3;
    // Wind
    private const float BloodWindQuicker = 0.3f;                       // at no health left

    private float _selfBurnUntil, _mendUntil, _mendRate, _berserkTick;
    private GameObject _burnFx, _berserkFx, _shell;
    private float _shellSpent, _surgeStored;
    private int _surgeHits;

    private bool Berserk => _berserkFx != null;

    /// <summary>The element of the Bloodbound gauntlet worn; false if there's none.</summary>
    private bool BloodElement(out ElementType element)
    {
        RunTimeGauntlet worn = _statsManager.WornStyle(GauntletStyle.Bloodbound);
        element = worn != null ? worn.Element : ElementType.Physical;
        return worn != null;
    }

    // Health just paid for a punch.
    private void BloodSpent(float health, ElementType element)
    {
        switch (element)
        {
            case ElementType.Fire: _selfBurnUntil = PlayerClock.time + SelfBurnSeconds; break;
            case ElementType.Lightning: _surgeStored += health; break;
            case ElementType.Ice:
                _shellSpent += health;
                if (_shell == null && _shellSpent >= ShellAt) _shell = Spawn(_bloodShellFx, transform.position, 1f, transform);
                break;
        }
    }

    private float BloodWindSpeed(AttackNode node)
    {
        if (node.StrikingHand == StrikeHand.Both) return 1f;
        RunTimeGauntlet gauntlet = GauntletOf(node.StrikingHand == StrikeHand.Right);
        if (gauntlet == null || gauntlet.BaseGauntlet == null || gauntlet.BaseGauntlet.Style != GauntletStyle.Bloodbound || gauntlet.Element != ElementType.Wind) return 1f;
        return 1f + BloodWindQuicker * (1f - Mathf.Clamp01(_healthScript.HealthPercentage));
    }

    private void TickBlood()
    {
        bool fire = BloodElement(out ElementType element) && element == ElementType.Fire && !_healthScript.IsDead;
        bool berserk = fire && _healthScript.HealthPercentage < BerserkAt;
        if (berserk && !Berserk)
        {
            _berserkFx = Spawn(_bloodBerserkFx, EnemyFx.FloorUnder(transform.position), 1f, transform);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Blood_Berserk", transform.position);
            _berserkTick = BerserkTick;
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(Vector3.up, 0.15f);
            HitFeel.Rumble(0.7f, 0.5f, 0.3f);
        }
        else if (!berserk && Berserk) { Fade(_berserkFx); _berserkFx = null; }

        // Berserk, the fire's round him and not on him.
        bool burning = fire && !berserk && PlayerClock.time < _selfBurnUntil;
        if (burning && _burnFx == null) _burnFx = Spawn(_bloodBurnFx, transform.position, 1f, transform);
        else if (!burning && _burnFx != null) { Fade(_burnFx); _burnFx = null; }
        if (burning) _healthScript.Spend(_healthScript.MaxHealth * SelfBurnShare * PlayerClock.deltaTime);

        if (berserk && (_berserkTick -= PlayerClock.deltaTime) <= 0f)
        {
            _berserkTick += BerserkTick;
            float damage = _statsManager.DamageOf(_statsManager.WornStyle(GauntletStyle.Bloodbound) == _statsManager.PrimaryGauntlet) * BerserkShare;
            foreach (BaseEnemy enemy in EnemiesAround(transform.position, BerserkRadius)) Sear(enemy, damage);
        }

        if (PlayerClock.time < _mendUntil && !_healthScript.IsDead)
            _healthScript.Heal(_mendRate * (Berserk ? BerserkHealing : 1f) * PlayerClock.deltaTime);
    }

    /// <summary>A Bloodbound hand's punch has landed (HitboxController).</summary>
    public void BloodHit(BaseEnemy enemy, float damage, ElementType element)
    {
        _healthScript.Heal(damage * BloodHeal * (Berserk ? BerserkHealing : 1f));

        if (element == ElementType.Fire && !enemy.IsDead())
        {
            StatusManager status = StatusManager.For(enemy);
            int suffering = (status.Get<BurnStatus>() != null ? 1 : 0) + (status.Get<FrostStatus>() != null ? 1 : 0) + (enemy.IsBlockingOrStunned() ? 1 : 0);
            if (suffering > 0)
            {
                _mendRate = _healthScript.MaxHealth * MendShare * suffering;
                _mendUntil = PlayerClock.time + MendSeconds;
            }
        }
        else if (element == ElementType.Lightning && ++_surgeHits >= SurgeHits)
        {
            _surgeHits = 0;
            if (_surgeStored <= 0f) return;
            float surge = _surgeStored * SurgePerHealth;
            _surgeStored = 0f;
            Spawn(_bloodSurgeFx, Mid(enemy));
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Blood_Surge", enemy.transform.position);
            _healthScript.Heal(SurgeHeal);
            if (!enemy.IsDead()) enemy.TakeDamage(surge);
            Feel(enemy, HitStrength.Heavy);
            HitFeel.SlowBeat(0.35f, 0.05f, 0.1f);
            AttackPassiveEffects.Chain(this, enemy, surge, SurgeJumps, SurgeRadius, next =>
            {
                _healthScript.Heal(SurgeHeal);
                Spawn(_bloodSurgeFx, Mid(next));
                Feel(next, HitStrength.Light);
            });
        }
    }

    // A hit coming in on a Bloodbound gauntlet. True if its ice shell took it whole.
    private bool BloodGuards(ref float damage, BaseEnemy attacker)
    {
        if (_shell != null)
        {
            Destroy(_shell);
            _shell = null;
            _shellSpent = 0f;
            Spawn(_bloodShatterFx, EnemyFx.FloorUnder(transform.position));
            FMODUnity.RuntimeManager.PlayOneShot("event:/Gauntlet/Blood_Shatter", transform.position);
            var frost = new AttackPassive { Active = true, Element = ElementType.Ice, Tier = 1 };
            foreach (BaseEnemy enemy in EnemiesAround(transform.position, ShatterRadius))
            {
                AttackPassiveEffects.OnHit(frost, enemy, 0, CombatInput.Heavy, this);
                Feel(enemy, HitStrength.Heavy);
            }
            if (PlayerCamera.Instance != null) PlayerCamera.Instance.Kick(Vector3.down, 0.18f);
            HitFeel.Rumble(0.7f, 0.9f, 0.2f);
            return true;
        }
        if (BloodElement(out ElementType element) && element == ElementType.Earth && damage > 0f)
        {
            // ponytail: Bleed keeps the harder of two overlapping hits rather than adding them; give it its own pool if that's too kind
            _healthScript.Bleed(damage / StoneSeconds, StoneSeconds, attacker != null ? attacker.gameObject : null, null);
            Spawn(_bloodStoneFx, transform.position, 1f, transform);
            HitFeel.Rumble(0.5f, 0.2f, 0.12f);
            damage = 0f;
        }
        return false;
    }
}
