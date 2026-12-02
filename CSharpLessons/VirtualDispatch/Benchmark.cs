using BenchmarkDotNet.Attributes;
using CSharpLessons.VirtualDispatch.Data;

namespace CSharpLessons.VirtualDispatch;

[MemoryDiagnoser]
public class Benchmark
{
    private const int EntityCount = 20_000;
    private const float DeltaTime = 0.016f;

    private EnemyBase[] _virtualEnemies = null!;
    private EnemyData[] _enumEnemies = null!;
    private EnemyData[] _meleeBatch = null!;
    private EnemyData[] _rangedBatch = null!;
    private EnemyData[] _tankBatch = null!;
    private EnemyData[] _swarmBatch = null!;

    [GlobalSetup]
    public void Setup()
    {
        _virtualEnemies = new EnemyBase[EntityCount];
        _enumEnemies = new EnemyData[EntityCount];
        int perKind = EntityCount / 4;
        _meleeBatch = new EnemyData[perKind];
        _rangedBatch = new EnemyData[perKind];
        _tankBatch = new EnemyData[perKind];
        _swarmBatch = new EnemyData[perKind];

        int m = 0, r = 0, t = 0, s = 0;
        for (int i = 0; i < EntityCount; i++)
        {
            var kind = (EnemyKind)((i * 7) & 3);
            float x = (i % 100) * 1.5f;
            float y = (i % 50) * 2.0f;
            float vx = ((i % 7) + 1) * 0.5f;
            float vy = ((i % 5) + 1) * 0.5f;
            float hp = 100f + (i % 50);
            float armor = 10f + (i % 15);
            float cd = 1.5f + (i % 3);

            _virtualEnemies[i] = kind switch
            {
                EnemyKind.Melee => new MeleeEnemy(x, y, vx, vy, hp, armor, cd),
                EnemyKind.Ranged => new RangedEnemy(x, y, vx, vy, hp, armor, cd),
                EnemyKind.Tank => new TankEnemy(x, y, vx, vy, hp, armor, cd),
                _ => new SwarmEnemy(x, y, vx, vy, hp, armor, cd)
            };

            var data = new EnemyData
            {
                X = x, Y = y, Vx = vx, Vy = vy, Health = hp, Armor = armor, Cooldown = cd, Kind = kind
            };
            _enumEnemies[i] = data;

            switch (kind)
            {
                case EnemyKind.Melee: _meleeBatch[m++] = data; break;
                case EnemyKind.Ranged: _rangedBatch[r++] = data; break;
                case EnemyKind.Tank: _tankBatch[t++] = data; break;
                default: _swarmBatch[s++] = data; break;
            }
        }
    }

    [Benchmark(Baseline = true)]
    public double ShuffledVirtualDispatch()
    {
        return EnemySystem.UpdateVirtual(_virtualEnemies, DeltaTime);
    }

    [Benchmark]
    public double ContiguousEnumSwitch()
    {
        return EnemySystem.UpdateEnumSwitch(_enumEnemies, DeltaTime);
    }

    [Benchmark]
    public double HomogeneousGenericStructBatches()
    {
        return EnemySystem.UpdateBatch<MeleeBehavior>(_meleeBatch, DeltaTime)
             + EnemySystem.UpdateBatch<RangedBehavior>(_rangedBatch, DeltaTime)
             + EnemySystem.UpdateBatch<TankBehavior>(_tankBatch, DeltaTime)
             + EnemySystem.UpdateBatch<SwarmBehavior>(_swarmBatch, DeltaTime);
    }
}
