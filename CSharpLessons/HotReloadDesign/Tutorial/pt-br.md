# Design de Hot-Reload: Buffers de Estado & Sistemas Stateless

## Índice

1. [Visão Geral](#visão-geral)
2. [Por que Grafos OOP Acoplados Quebram Hot-Reload](#por-que-grafos-oop-acoplados-quebram-hot-reload)
3. [Objetos com Estado vs. Estado + Sistema Separados](#objetos-com-estado-vs-estado--sistema-separados)
4. [Abordagem Ingênua: Migração em `StatefulWorld`](#abordagem-ingênua-migração-em-statefulworld)
5. [Abordagem Otimizada: Troca em `HotReloadWorld`](#abordagem-otimizada-troca-em-hotreloadworld)
6. [Resultados do Benchmark](#resultados-do-benchmark)
7. [Armadilhas Comuns](#armadilhas-comuns)
8. [Diagnóstico e Profiling](#diagnóstico-e-profiling)
9. [Resumo](#resumo)

---

## Visão Geral

Recarregar regras ou parâmetros de gameplay em tempo de execução fica custoso quando entidades misturam estado mutável (`Health`, `Energy`, `PositionX`) e comportamento dentro de classes no heap. Isso obriga a reiniciar a simulação ou alocar e migrar cada objeto.

Esta lição compara duas arquiteturas em 20.000 entidades recarregadas de `v1` para `v2` no meio da simulação:

- `StatefulWorld`: Realoca e migra 20.000 instâncias de `StatefulAgent` no reload.
- `HotReloadWorld`: Mantém structs `AgentState[]` contíguas separadas de `SimulationRules` imutável e de sistemas stateless `ISimulationRuleSystem`.

---

## Por que Grafos OOP Acoplados Quebram Hot-Reload

1. **Picos de alocação na migração**: Recriar 20.000 objetos `StatefulAgent` aloca `1.280.057 B` (`~1,22 MB`) e dispara GC Gen0, Gen1 e Gen2.
2. **Risco de perda de estado**: Qualquer campo esquecido na migração volta ao valor padrão silenciosamente.
3. **Pointer chasing**: Mesmo sem reload, percorrer 20.000 objetos espalhados no heap prejudica o hardware prefetcher.

---

## Objetos com Estado vs. Estado + Sistema Separados

```mermaid
flowchart LR
    R["Reload de Regra / Lógica (v1 -> v2)"] --> N["StatefulWorld: new StatefulAgent[20k] + cópia (1,28 MB)"]
    R --> S["HotReloadWorld: troca _rules + _system (O(1), 0 B)"]
    B["Buffer contíguo AgentState[20k] (intacto)"] --> S
```

Como `AgentState[]` guarda apenas dados e `RulesV2System` não possui campos mutáveis, o hot-swap resume-se a trocar duas referências.

---

## Abordagem Ingênua: Migração em `StatefulWorld`

```csharp
public void ReloadToV2(SimulationRules newRules)
{
    var migrated = new StatefulAgent[Agents.Length];
    for (int i = 0; i < Agents.Length; i++)
    {
        var old = Agents[i];
        migrated[i] = new StatefulAgent(
            old.Health, old.Energy, old.PositionX, old.VelocityX,
            old.TicksAlive, newRules, useV2: true);
    }
    Agents = migrated;
}
```

---

## Abordagem Otimizada: Troca em `HotReloadWorld`

```csharp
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
```

---

## Resultados do Benchmark

Medido com BenchmarkDotNet v0.15.8 no .NET 9.0.22 (AMD Ryzen 7 5800X, 20.000 entidades):

| Método | Média | Razão | Gen0 | Gen1 | Gen2 | Alocado |
|---|---:|---:|---:|---:|---:|---:|
| `StatefulReloadAndStep` | 1.191,34 us | 1,01 | 97,6563 | 95,7031 | 48,8281 | 1.280.057 B |
| `SeparatedHotReloadAndStep` | 72,52 us | 0,06 | - | - | - | - |

`SeparatedHotReloadAndStep` é **`16,43x` mais rápido**, provoca **zero coletas de GC** e aloca **`0 B`**.

---

## Armadilhas Comuns

1. **Evolução de schema**: Adicionar ou reordenar campos em `AgentState` muda o layout em memória; trate alterações estruturais com migração versionada.
2. **Estado mutável escondido no sistema**: Guardar caches ou contadores em `RulesV2System` reintroduz perda de estado no swap. Mantenha sistemas stateless.
3. **Cópias antigas de `SimulationRules`**: Passe `in SimulationRules` por referência em vez de replicar em cada entidade.

---

## Diagnóstico e Profiling

- **BenchmarkDotNet `[MemoryDiagnoser]`**: Confirma zero coletas Gen0/Gen1/Gen2 no reload.
- **`GC.GetAllocatedBytesForCurrentThread()`**: Garante `0 B` em `SwapRules` + `Step` após warmup.

---

## Resumo

| Arquitetura | Custo do Reload | Alocado (20k) | Pressão de GC | Segurança do Estado |
|---|---:|---:|---|---|
| `StatefulAgent[]` acoplado | 1.191,34 us | 1.280.057 B | Gen0 / Gen1 / Gen2 | Sujeito a erro de cópia |
| `AgentState[]` separado + swap | 72,52 us (`16,43x` mais rápido) | 0 B | Nenhuma | Preservado no local |
