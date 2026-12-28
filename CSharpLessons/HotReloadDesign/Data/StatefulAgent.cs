namespace CSharpLessons.HotReloadDesign.Data;

public sealed class StatefulAgent
{
    public float Health;
    public float Energy;
    public float PositionX;
    public float VelocityX;
    public int TicksAlive;
    public SimulationRules Rules;
    private readonly bool _useV2;

    public StatefulAgent(float health, float energy, float posX, float velX, int ticksAlive, SimulationRules rules, bool useV2)
    {
        Health = health;
        Energy = energy;
        PositionX = posX;
        VelocityX = velX;
        TicksAlive = ticksAlive;
        Rules = rules;
        _useV2 = useV2;
    }

    public void Step(float dt)
    {
        if (_useV2)
        {
            VelocityX = (VelocityX + 1.5f * dt) * (1f - Rules.Drag * dt);
            PositionX += VelocityX * dt;
            Energy += Rules.EnergyRegen * dt;
            Health = MathF.Max(0f, Health - Rules.PoisonDrain * dt);
            TicksAlive++;
        }
        else
        {
            VelocityX *= 1f - Rules.Drag * dt;
            PositionX += VelocityX * dt;
            Energy += Rules.EnergyRegen * dt;
            TicksAlive++;
        }
    }
}

public sealed class StatefulWorld
{
    public StatefulAgent[] Agents { get; private set; }

    public StatefulWorld(int count, SimulationRules initialRules)
    {
        Agents = new StatefulAgent[count];
        for (int i = 0; i < count; i++)
            Agents[i] = new StatefulAgent(100f, 50f, i * 0.1f, 5f + (i % 7), 0, initialRules, useV2: false);
    }

    public void ReloadToV2(SimulationRules newRules)
    {
        var migrated = new StatefulAgent[Agents.Length];
        for (int i = 0; i < Agents.Length; i++)
        {
            var old = Agents[i];
            migrated[i] = new StatefulAgent(old.Health, old.Energy, old.PositionX, old.VelocityX, old.TicksAlive, newRules, useV2: true);
        }
        Agents = migrated;
    }

    public double Step(float dt)
    {
        double sum = 0;
        for (int i = 0; i < Agents.Length; i++)
        {
            Agents[i].Step(dt);
            sum += Agents[i].PositionX + Agents[i].Health + Agents[i].Energy;
        }
        return sum;
    }
}
