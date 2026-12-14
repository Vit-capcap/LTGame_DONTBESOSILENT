using UnityEngine;

[DisallowMultipleComponent]
public class Map003PlayerCondition : MonoBehaviour
{
    public const float InjuryMultiplier = .5f;
    public bool IsDead { get; private set; }
    public bool IsInjured { get; private set; }
    public float MoveMultiplier => IsInjured ? InjuryMultiplier : 1f;
    public float JumpHeightMultiplier => IsInjured ? InjuryMultiplier : 1f;

    public bool ApplyHit()
    {
        if (IsDead) return false;
        IsDead = true;
        return true;
    }
}
