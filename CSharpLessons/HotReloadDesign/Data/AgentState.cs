using System;

namespace CSharpLessons.HotReloadDesign.Data;

public struct AgentState
{
    public float Health;
    public float Energy;
    public float PositionX;
    public float VelocityX;
    public int TicksAlive;

    public AgentState(float health, float energy, float positionX, float velocityX)
    {
        Health = health;
        Energy = energy;
        PositionX = positionX;
        VelocityX = velocityX;
        TicksAlive = 0;
    }
}

public readonly struct SimulationRules
{
    public readonly float EnergyRegen;
    public readonly float Drag;
    public readonly float PoisonDrain;

    public SimulationRules(float energyRegen, float drag, float poisonDrain)
    {
        EnergyRegen = energyRegen;
        Drag = drag;
        PoisonDrain = poisonDrain;
    }
}

public interface ISimulationRuleSystem
{
    void Step(Span<AgentState> states, in SimulationRules rules, float dt);
}

public sealed class RulesV1System : ISimulationRuleSystem
{
    public static readonly RulesV1System Instance = new();

    public void Step(Span<AgentState> states, in SimulationRules rules, float dt)
    {
        for (int i = 0; i < states.Length; i++)
        {
            ref AgentState s = ref states[i];
            s.VelocityX *= 1f - rules.Drag * dt;
            s.PositionX += s.VelocityX * dt;
            s.Energy += rules.EnergyRegen * dt;
            s.TicksAlive++;
        }
    }
}

public sealed class RulesV2System : ISimulationRuleSystem
{
    public static readonly RulesV2System Instance = new();

    public void Step(Span<AgentState> states, in SimulationRules rules, float dt)
    {
        for (int i = 0; i < states.Length; i++)
        {
            ref AgentState s = ref states[i];
            s.VelocityX = (s.VelocityX + 1.5f * dt) * (1f - rules.Drag * dt);
            s.PositionX += s.VelocityX * dt;
            s.Energy += rules.EnergyRegen * dt;
            s.Health = MathF.Max(0f, s.Health - rules.PoisonDrain * dt);
            s.TicksAlive++;
        }
    }
}
