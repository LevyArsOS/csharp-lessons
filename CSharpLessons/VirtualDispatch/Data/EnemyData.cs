namespace CSharpLessons.VirtualDispatch.Data;

public struct EnemyData
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Health;
    public float Armor;
    public float Cooldown;
    public EnemyKind Kind;
}

public interface IEnemyBehavior
{
    float Step(ref EnemyData state, float dt);
}

public readonly struct MeleeBehavior : IEnemyBehavior
{
    public float Step(ref EnemyData s, float dt)
    {
        s.X += s.Vx * dt * 1.15f;
        s.Y += s.Vy * dt * 1.15f;
        s.Cooldown = s.Cooldown > dt ? s.Cooldown - dt : 0f;
        return (s.Health * 0.5f) + (s.Armor * 0.25f) - s.Cooldown;
    }
}

public readonly struct RangedBehavior : IEnemyBehavior
{
    public float Step(ref EnemyData s, float dt)
    {
        s.X += s.Vx * dt * 0.85f;
        s.Y += s.Vy * dt * 0.85f;
        s.Cooldown = s.Cooldown > dt ? s.Cooldown - (dt * 1.5f) : 0f;
        if (s.Cooldown < 0f) s.Cooldown = 0f;
        return (s.Health * 0.35f) + (s.Cooldown * 2.0f);
    }
}

public readonly struct TankBehavior : IEnemyBehavior
{
    public float Step(ref EnemyData s, float dt)
    {
        s.X += s.Vx * dt * 0.55f;
        s.Y += s.Vy * dt * 0.55f;
        s.Cooldown = s.Cooldown > dt ? s.Cooldown - (dt * 0.5f) : 0f;
        return (s.Health * 0.75f) + (s.Armor * 1.25f);
    }
}

public readonly struct SwarmBehavior : IEnemyBehavior
{
    public float Step(ref EnemyData s, float dt)
    {
        s.X += s.Vx * dt * 1.45f;
        s.Y += s.Vy * dt * 1.45f;
        s.Cooldown = s.Cooldown > dt ? s.Cooldown - (dt * 2.0f) : 0f;
        if (s.Cooldown < 0f) s.Cooldown = 0f;
        return (s.Health * 0.25f) + s.X + s.Y;
    }
}

public static class EnemySystem
{
    public static double UpdateVirtual(EnemyBase[] enemies, float dt)
    {
        double threat = 0.0;
        for (int i = 0; i < enemies.Length; i++)
        {
            threat += enemies[i].Step(dt);
        }
        return threat;
    }

    public static double UpdateEnumSwitch(Span<EnemyData> enemies, float dt)
    {
        double threat = 0.0;
        for (int i = 0; i < enemies.Length; i++)
        {
            ref EnemyData s = ref enemies[i];
            threat += s.Kind switch
            {
                EnemyKind.Melee => default(MeleeBehavior).Step(ref s, dt),
                EnemyKind.Ranged => default(RangedBehavior).Step(ref s, dt),
                EnemyKind.Tank => default(TankBehavior).Step(ref s, dt),
                EnemyKind.Swarm => default(SwarmBehavior).Step(ref s, dt),
                _ => throw new ArgumentOutOfRangeException(nameof(enemies), s.Kind, "Unknown EnemyKind.")
            };
        }
        return threat;
    }

    public static double UpdateBatch<TBehavior>(Span<EnemyData> enemies, float dt)
        where TBehavior : struct, IEnemyBehavior
    {
        double threat = 0.0;
        TBehavior behavior = default;
        for (int i = 0; i < enemies.Length; i++)
        {
            threat += behavior.Step(ref enemies[i], dt);
        }
        return threat;
    }
}
