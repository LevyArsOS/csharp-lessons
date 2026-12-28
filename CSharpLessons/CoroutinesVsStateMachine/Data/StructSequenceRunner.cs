using System;

namespace CSharpLessons.CoroutinesVsStateMachine.Data;

public static class StructSequenceRunner
{
    public static AbilitySequenceState[] CreateBatch(int count)
    {
        var items = new AbilitySequenceState[count];
        for (int i = 0; i < count; i++)
            items[i] = new AbilitySequenceState(10f + (i % 7) * 2.5f);
        return items;
    }

    public static float StepAll(Span<AbilitySequenceState> states, float dt)
    {
        float sum = 0f;
        for (int i = 0; i < states.Length; i++)
        {
            ref AbilitySequenceState s = ref states[i];
            if (s.Phase != AbilityPhase.Completed)
            {
                s.Timer -= dt;
                if (s.Timer <= 1e-6f)
                {
                    switch (s.Phase)
                    {
                        case AbilityPhase.Windup:
                            s.Phase = AbilityPhase.ActiveStrike;
                            s.TotalDamage += s.BaseDamage;
                            s.Timer = AbilityConfig.ActiveDuration;
                            break;
                        case AbilityPhase.ActiveStrike:
                            s.Phase = AbilityPhase.Recovery;
                            s.TotalDamage += s.BaseDamage * 0.25f;
                            s.Timer = AbilityConfig.RecoveryDuration;
                            break;
                        case AbilityPhase.Recovery:
                            s.Phase = AbilityPhase.Cooldown;
                            s.Timer = AbilityConfig.CooldownDuration;
                            break;
                        case AbilityPhase.Cooldown:
                            s.Phase = AbilityPhase.Completed;
                            s.Timer = 0f;
                            break;
                    }
                }
            }
            sum += s.TotalDamage;
        }
        return sum;
    }
}
