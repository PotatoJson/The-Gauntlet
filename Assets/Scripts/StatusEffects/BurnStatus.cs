using UnityEngine;

public class BurnStatus : BaseStatusEffect
{
    private float _dps;
    private float _tickTimer = 0f;
    private int _most; // how high it stacks

    /// <summary>How many times over it burns.</summary>
    public int Stacks { get; private set; } = 1;

    //BurnStatus Constructor
    public BurnStatus(float damagePerSecond, float duration, int mostStacks = 1)
    {
        _most = Mathf.Max(1, mostStacks);
        this.StatusID = "Burn";
        this._dps = damagePerSecond;
        Initialize(duration);
    }

    // Set alight again: the hotter of the two, for as long as the longer, and once more over where it stacks. It goes on ticking through it, however often that is.
    public override bool TakeIn(BaseStatusEffect again)
    {
        if (!(again is BurnStatus burn)) return false;
        _dps = Mathf.Max(_dps, burn._dps);
        if (burn._most > 1) Stacks = Mathf.Max(Stacks, Mathf.Min(burn._most, Stacks + 1));
        if (burn.Duration > timeRemaining) Initialize(burn.Duration);
        return true;
    }

    public override void OnApply(BaseEnemy target)
    {
        // spawn fire particles around enemy
        Debug.Log($"{target.name} caught on fire!");
    }

    public override void OnTick(BaseEnemy target)
    {
        // Deal damage once every second
        _tickTimer += Time.deltaTime;
        if (_tickTimer >= 1f)
        {
            BaseEnemy.IsDotTick = true; // hurts, but doesn't flinch them out of what they're doing
            try { target.TakeDamage(_dps * Stacks); }
            finally { BaseEnemy.IsDotTick = false; }
            if (!target.IsDead()) HitFlash.For(target).Flash(0.05f); // seen to hurt, without the pause of a hit
            _tickTimer -= 1f;
        }
    }

    public override void OnRemove(BaseEnemy target)
    {
        // turn fire particles off
        Debug.Log($"{target.name} stopped burning.");
    }
}
