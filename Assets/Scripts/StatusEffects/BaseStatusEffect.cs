using UnityEngine;

public abstract class BaseStatusEffect
{
    public string StatusID;
    public float Duration;
    protected float timeRemaining;

    public void Initialize(float duration)
    {
        this.Duration = duration;
        this.timeRemaining = duration;
    }

    /// <summary>Seconds left of it.</summary>
    public float Remaining => Mathf.Max(0f, timeRemaining);

    /// <summary>The same status, put on again: true if this one has taken it in, and the new one isn't needed.</summary>
    public virtual bool TakeIn(BaseStatusEffect again) => false;

    public abstract void OnApply(BaseEnemy target);

    public abstract void OnTick(BaseEnemy target);

    public abstract void OnRemove(BaseEnemy target);

    public bool UpdateTimer(float deltaTime)
    {
        timeRemaining -= deltaTime;
        return timeRemaining <= 0;
    }
}
