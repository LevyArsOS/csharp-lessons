using CSharpLessons.VirtualDispatch.Data;
using Xunit;

namespace CSharpLessons.Tests.VirtualDispatch;

public sealed class VirtualDispatchTests
{
    [Fact]
    public void AllThreeDispatchStrategiesProduceIdenticalStatesAndZeroAllocations()
    {
        const int count = 20_000;
        const float dt = 0.016f;
        int perKind = count / 4;

        var virtualArr = new EnemyBase[count];
        var enumArr = new EnemyData[count];
        var melee = new EnemyData[perKind];
        var ranged = new EnemyData[perKind];
        var tank = new EnemyData[perKind];
        var swarm = new EnemyData[perKind];

        int m = 0, r = 0, t = 0, s = 0;
        for (int i = 0; i < count; i++)
        {
            var kind = (EnemyKind)(i & 3);
            float x = i * 0.25f, y = i * 0.5f, vx = 2.0f, vy = 3.0f, hp = 120f, armor = 15f, cd = 2.0f;

            virtualArr[i] = kind switch
            {
                EnemyKind.Melee => new MeleeEnemy(x, y, vx, vy, hp, armor, cd),
                EnemyKind.Ranged => new RangedEnemy(x, y, vx, vy, hp, armor, cd),
                EnemyKind.Tank => new TankEnemy(x, y, vx, vy, hp, armor, cd),
                _ => new SwarmEnemy(x, y, vx, vy, hp, armor, cd)
            };

            var d = new EnemyData
            {
                X = x, Y = y, Vx = vx, Vy = vy, Health = hp, Armor = armor, Cooldown = cd, Kind = kind
            };
            enumArr[i] = d;
            switch (kind)
            {
                case EnemyKind.Melee: melee[m++] = d; break;
                case EnemyKind.Ranged: ranged[r++] = d; break;
                case EnemyKind.Tank: tank[t++] = d; break;
                default: swarm[s++] = d; break;
            }
        }

        // Warmup JIT and TieredCompilation before measuring allocations.
        for (int w = 0; w < 40; w++)
        {
            _ = EnemySystem.UpdateVirtual(virtualArr.AsSpan(0, 4).ToArray(), dt);
            _ = EnemySystem.UpdateEnumSwitch(enumArr.AsSpan(0, 4), dt);
            _ = EnemySystem.UpdateBatch<MeleeBehavior>(melee.AsSpan(0, 1), dt);
            _ = EnemySystem.UpdateBatch<RangedBehavior>(ranged.AsSpan(0, 1), dt);
            _ = EnemySystem.UpdateBatch<TankBehavior>(tank.AsSpan(0, 1), dt);
            _ = EnemySystem.UpdateBatch<SwarmBehavior>(swarm.AsSpan(0, 1), dt);
        }

        long beforeV = GC.GetAllocatedBytesForCurrentThread();
        double threatV = EnemySystem.UpdateVirtual(virtualArr, dt);
        long allocV = GC.GetAllocatedBytesForCurrentThread() - beforeV;

        long beforeE = GC.GetAllocatedBytesForCurrentThread();
        double threatE = EnemySystem.UpdateEnumSwitch(enumArr, dt);
        long allocE = GC.GetAllocatedBytesForCurrentThread() - beforeE;

        long beforeB = GC.GetAllocatedBytesForCurrentThread();
        double threatB = EnemySystem.UpdateBatch<MeleeBehavior>(melee, dt)
                       + EnemySystem.UpdateBatch<RangedBehavior>(ranged, dt)
                       + EnemySystem.UpdateBatch<TankBehavior>(tank, dt)
                       + EnemySystem.UpdateBatch<SwarmBehavior>(swarm, dt);
        long allocB = GC.GetAllocatedBytesForCurrentThread() - beforeB;

        Assert.Equal(0L, allocV);
        Assert.Equal(0L, allocE);
        Assert.Equal(0L, allocB);
        Assert.Equal(threatV, threatE, precision: 2);
        Assert.Equal(threatV, threatB, precision: 2);
    }

    [Fact]
    public void EdgeCasesAndUnknownEnumTagAreHandledCleanly()
    {
        Assert.Equal(0.0, EnemySystem.UpdateVirtual([], 0.016f));
        Assert.Equal(0.0, EnemySystem.UpdateEnumSwitch(Span<EnemyData>.Empty, 0.016f));
        Assert.Equal(0.0, EnemySystem.UpdateBatch<MeleeBehavior>(Span<EnemyData>.Empty, 0.016f));

        var invalid = new[] { new EnemyData { Kind = (EnemyKind)99 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => EnemySystem.UpdateEnumSwitch(invalid, 0.016f));

        var dtZero = new[] { new EnemyData { X = 10f, Y = 20f, Health = 100f, Armor = 10f, Cooldown = 1f, Kind = EnemyKind.Tank } };
        double threat = EnemySystem.UpdateEnumSwitch(dtZero, 0f);
        Assert.Equal(87.5, threat, precision: 3);
        Assert.Equal(10f, dtZero[0].X);
    }
}
