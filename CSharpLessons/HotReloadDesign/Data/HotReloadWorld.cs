namespace CSharpLessons.HotReloadDesign.Data;

public sealed class HotReloadWorld
{
    public AgentState[] States { get; }
    private SimulationRules _rules;
    private ISimulationRuleSystem _system;

    public HotReloadWorld(int count, in SimulationRules initialRules, ISimulationRuleSystem initialSystem)
    {
        States = new AgentState[count];
        for (int i = 0; i < count; i++)
            States[i] = new AgentState(100f, 50f, i * 0.1f, 5f + (i % 7));
        _rules = initialRules;
        _system = initialSystem;
    }

    public void SwapRules(in SimulationRules newRules, ISimulationRuleSystem newSystem)
    {
        _rules = newRules;
        _system = newSystem;
    }

    public double Step(float dt)
    {
        _system.Step(States, in _rules, dt);
        double sum = 0;
        for (int i = 0; i < States.Length; i++)
            sum += States[i].PositionX + States[i].Health + States[i].Energy;
        return sum;
    }
}
