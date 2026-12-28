namespace CSharpLessons.CoroutinesVsStateMachine.Data;

public enum AbilityPhase : byte
{
    Windup = 0,
    ActiveStrike = 1,
    Recovery = 2,
    Cooldown = 3,
    Completed = 4
}

public static class AbilityConfig
{
    public const float WindupDuration = 0.20f;
    public const float ActiveDuration = 0.10f;
    public const float RecoveryDuration = 0.15f;
    public const float CooldownDuration = 0.30f;
}

public struct AbilitySequenceState
{
    public AbilityPhase Phase;
    public float Timer;
    public float BaseDamage;
    public float TotalDamage;

    public AbilitySequenceState(float baseDamage)
    {
        Phase = AbilityPhase.Windup;
        Timer = AbilityConfig.WindupDuration;
        BaseDamage = baseDamage;
        TotalDamage = 0f;
    }

    public void Reset(float baseDamage)
    {
        Phase = AbilityPhase.Windup;
        Timer = AbilityConfig.WindupDuration;
        BaseDamage = baseDamage;
        TotalDamage = 0f;
    }
}
