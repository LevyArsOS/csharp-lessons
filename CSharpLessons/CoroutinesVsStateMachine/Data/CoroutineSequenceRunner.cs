using System.Collections;

namespace CSharpLessons.CoroutinesVsStateMachine.Data;

public sealed class WaitDelay
{
    public float Remaining { get; set; }

    public WaitDelay(float seconds)
    {
        Remaining = seconds;
    }
}

public sealed class CoroutineSequenceInstance
{
    public AbilityPhase Phase { get; private set; }
    public float TotalDamage { get; private set; }
    public float BaseDamage { get; }
    private IEnumerator? _routine;
    private WaitDelay? _pendingWait;

    public CoroutineSequenceInstance(float baseDamage)
    {
        BaseDamage = baseDamage;
        Restart();
    }

    public void Restart()
    {
        Phase = AbilityPhase.Windup;
        TotalDamage = 0f;
        _pendingWait = null;
        _routine = Run();
        _routine.MoveNext();
        _pendingWait = _routine.Current as WaitDelay;
    }

    public void Step(float dt)
    {
        if (Phase == AbilityPhase.Completed || _routine is null)
            return;

        if (_pendingWait is not null)
        {
            _pendingWait.Remaining -= dt;
            if (_pendingWait.Remaining > 1e-6f)
                return;
        }

        if (_routine.MoveNext())
            _pendingWait = _routine.Current as WaitDelay;
        else
            _pendingWait = null;
    }

    private IEnumerator Run()
    {
        Phase = AbilityPhase.Windup;
        yield return new WaitDelay(AbilityConfig.WindupDuration);

        Phase = AbilityPhase.ActiveStrike;
        TotalDamage += BaseDamage;
        yield return new WaitDelay(AbilityConfig.ActiveDuration);

        Phase = AbilityPhase.Recovery;
        TotalDamage += BaseDamage * 0.25f;
        yield return new WaitDelay(AbilityConfig.RecoveryDuration);

        Phase = AbilityPhase.Cooldown;
        yield return new WaitDelay(AbilityConfig.CooldownDuration);

        Phase = AbilityPhase.Completed;
    }
}

public static class CoroutineSequenceRunner
{
    public static CoroutineSequenceInstance[] CreateBatch(int count)
    {
        var items = new CoroutineSequenceInstance[count];
        for (int i = 0; i < count; i++)
            items[i] = new CoroutineSequenceInstance(10f + (i % 7) * 2.5f);
        return items;
    }

    public static float StepAll(CoroutineSequenceInstance[] items, float dt)
    {
        float sum = 0f;
        for (int i = 0; i < items.Length; i++)
        {
            items[i].Step(dt);
            sum += items[i].TotalDamage;
        }
        return sum;
    }
}
