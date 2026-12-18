namespace CSharpLessons.ParallelLoops.Data;

/// <summary>
/// 32-byte value-type physics state updated independently per entity.
/// </summary>
public struct PhysicsBody
{
    public float X;
    public float Y;
    public float Z;
    public float Vx;
    public float Vy;
    public float Vz;
    public float Drag;
    public int IsActive;

    public PhysicsBody(float x, float y, float z, float vx, float vy, float vz, float drag, int isActive)
    {
        X = x;
        Y = y;
        Z = z;
        Vx = vx;
        Vy = vy;
        Vz = vz;
        Drag = drag;
        IsActive = isActive;
    }

    public bool Step(float dt)
    {
        if (IsActive == 0)
        {
            return false;
        }

        Vx *= Drag;
        Vy *= Drag;
        Vz *= Drag;
        X += Vx * dt;
        Y += Vy * dt;
        Z += Vz * dt;
        return (X * X) + (Y * Y) + (Z * Z) < 10_000.0f;
    }
}
