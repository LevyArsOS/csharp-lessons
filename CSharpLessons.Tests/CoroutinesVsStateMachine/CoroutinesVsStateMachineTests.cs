using System;
using CSharpLessons.CoroutinesVsStateMachine.Data;
using Xunit;

namespace CSharpLessons.Tests.CoroutinesVsStateMachine;

public class CoroutinesVsStateMachineTests
{
    [Fact]
    public void StructStateMachineMatchesCoroutinesAcross5000SequencesAnd60Ticks()
    {
        const int count = 5_000;
        const int ticks = 60;
        const float dt = 1f / 60f;

        var coroutines = CoroutineSequenceRunner.CreateBatch(count);
        var structs = StructSequenceRunner.CreateBatch(count);

        for (int t = 0; t < ticks; t++)
        {
            float cSum = CoroutineSequenceRunner.StepAll(coroutines, dt);
            float sSum = StructSequenceRunner.StepAll(structs, dt);
            Assert.Equal(cSum, sSum, precision: 2);
        }

        for (int i = 0; i < count; i++)
        {
            Assert.Equal(coroutines[i].Phase, structs[i].Phase);
            Assert.Equal(coroutines[i].TotalDamage, structs[i].TotalDamage, precision: 4);
            Assert.Equal(AbilityPhase.Completed, structs[i].Phase);
        }
    }

    [Fact]
    public void StructStateMachineStepAndResetAllocateZeroBytes()
    {
        var states = StructSequenceRunner.CreateBatch(256);
        _ = StructSequenceRunner.StepAll(states, 1f / 60f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < states.Length; i++)
            states[i].Reset(12f);
        for (int t = 0; t < 10; t++)
            _ = StructSequenceRunner.StepAll(states, 1f / 60f);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0L, after - before);
    }
}
