using System;
using CSharpLessons.HotReloadDesign.Data;
using Xunit;

namespace CSharpLessons.Tests.HotReloadDesign;

public class HotReloadDesignTests
{
    [Fact]
    public void SeparatedWorldPreservesStateMatchesMigratedGraphAndAllocatesZeroBytes()
    {
        const int count = 20_000;
        const float dt = 1f / 60f;
        var v1 = new SimulationRules(2.0f, 0.05f, 0.0f);
        var v2 = new SimulationRules(3.5f, 0.10f, 1.2f);

        var stateful = new StatefulWorld(count, v1);
        var separated = new HotReloadWorld(count, v1, RulesV1System.Instance);

        for (int t = 0; t < 10; t++)
        {
            Assert.Equal(stateful.Step(dt), separated.Step(dt), precision: 4);
        }

        // Warm up v2 path once on a tiny world so JIT settles
        var warm = new HotReloadWorld(4, v1, RulesV1System.Instance);
        warm.SwapRules(v2, RulesV2System.Instance);
        _ = warm.Step(dt);

        stateful.ReloadToV2(v2);

        long before = GC.GetAllocatedBytesForCurrentThread();
        separated.SwapRules(v2, RulesV2System.Instance);
        double sepSum = separated.Step(dt);
        long after = GC.GetAllocatedBytesForCurrentThread();

        double stSum = stateful.Step(dt);
        Assert.Equal(stSum, sepSum, precision: 4);
        Assert.Equal(0L, after - before);

        for (int i = 0; i < count; i++)
        {
            Assert.Equal(11, separated.States[i].TicksAlive);
            Assert.Equal(stateful.Agents[i].Health, separated.States[i].Health, precision: 4);
            Assert.Equal(stateful.Agents[i].Energy, separated.States[i].Energy, precision: 4);
            Assert.Equal(stateful.Agents[i].PositionX, separated.States[i].PositionX, precision: 4);
        }
    }
}
