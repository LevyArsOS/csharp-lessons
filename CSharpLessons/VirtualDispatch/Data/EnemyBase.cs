namespace CSharpLessons.VirtualDispatch.Data;

public enum EnemyKind : byte
{
    Melee = 0,
    Ranged = 1,
    Tank = 2,
    Swarm = 3
}

/// <summary>
/// Naive OOP hierarchy: scattered heap objects dispatched via virtual calls.
/// </summary>
public abstract class EnemyBase
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Health;
    public float Armor;
    public float Cooldown;

    protected EnemyBase(float x, float y, float vx, float vy, float health, float armor, float cooldown)
    {
        X = x;
        Y = y;
        Vx = vx;
        Vy = vy;
        Health = health;
        Armor = armor;
        Cooldown = cooldown;
    }

    public abstract float Step(float dt);
}

public sealed class MeleeEnemy(float x, float y, float vx, float vy, float health, float armor, float cooldown)
    : EnemyBase(x, y, vx, vy, health, armor, cooldown)
{
    public override float Step(float dt)
    {
        X += Vx * dt * 1.15f;
        Y += Vy * dt * 1.15f;
        Cooldown = Cooldown > dt ? Cooldown - dt : 0f;
        return (Health * 0.5f) + (Armor * 0.25f) - Cooldown;
    }
}

public sealed class RangedEnemy(float x, float y, float vx, float vy, float health, float armor, float cooldown)
    : EnemyBase(x, y, vx, vy, health, armor, cooldown)
{
    public override float Step(float dt)
    {
        X += Vx * dt * 0.85f;
        Y += Vy * dt * 0.85f;
        Cooldown = Cooldown > dt ? Cooldown - (dt * 1.5f) : 0f;
        if (Cooldown < 0f) Cooldown = 0f;
        return (Health * 0.35f) + (Cooldown * 2.0f);
    }
}

public sealed class TankEnemy(float x, float y, float vx, float vy, float health, float armor, float cooldown)
    : EnemyBase(x, y, vx, vy, health, armor, cooldown)
{
    public override float Step(float dt)
    {
        X += Vx * dt * 0.55f;
        Y += Vy * dt * 0.55f;
        Cooldown = Cooldown > dt ? Cooldown - (dt * 0.5f) : 0f;
        return (Health * 0.75f) + (Armor * 1.25f);
    }
}

public sealed class SwarmEnemy(float x, float y, float vx, float vy, float health, float armor, float cooldown)
    : EnemyBase(x, y, vx, vy, health, armor, cooldown)
{
    public override float Step(float dt)
    {
        X += Vx * dt * 1.45f;
        Y += Vy * dt * 1.45f;
        Cooldown = Cooldown > dt ? Cooldown - (dt * 2.0f) : 0f;
        if (Cooldown < 0f) Cooldown = 0f;
        return (Health * 0.25f) + X + Y;
    }
}
