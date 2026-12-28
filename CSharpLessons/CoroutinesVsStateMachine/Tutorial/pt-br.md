# Coroutines vs. Máquina de Estados em Struct

## Índice

1. [Visão Geral](#visão-geral)
2. [O que o Compilador C# Gera para `IEnumerator`](#o-que-o-compilador-c-gera-para-ienumerator)
3. [Classes Iteradoras no Heap vs. Structs Contíguas](#classes-iteradoras-no-heap-vs-structs-contíguas)
4. [Abordagem Ingênua: Coroutines `IEnumerator`](#abordagem-ingênua-coroutines-ienumerator)
5. [Abordagem Otimizada: Array de Structs `AbilitySequenceState`](#abordagem-otimizada-array-de-structs-abilitysequencestate)
6. [Resultados do Benchmark](#resultados-do-benchmark)
7. [Armadilhas Comuns](#armadilhas-comuns)
8. [Diagnóstico e Profiling](#diagnóstico-e-profiling)
9. [Resumo](#resumo)

---

## Visão Geral

Em loops de jogos C# (especialmente Unity), coroutines `IEnumerator` permitem escrever sequências multi-fase com `yield return`. Por baixo dos panos, porém, cada coroutine iniciada aloca uma classe de máquina de estados no heap (`<Run>d__`) além de objetos de espera (`WaitDelay` / `WaitForSeconds`), pressionando o GC quando milhares de sequências rodam ao mesmo tempo.

Esta lição compara duas abordagens em 5.000 sequências de habilidade simultâneas (`Windup -> ActiveStrike -> Recovery -> Cooldown -> Completed`) por 60 ticks:

- `CoroutineSequenceRunner`: Classes iteradoras `IEnumerator` alocadas no heap retornando tokens `WaitDelay`.
- `StructSequenceRunner`: Array contíguo de structs `AbilitySequenceState[]` atualizado via `Span<AbilitySequenceState>`.

---

## O que o Compilador C# Gera para `IEnumerator`

Ao escrever `private IEnumerator Run() { ... yield return new WaitDelay(...); }`, o compilador Roslyn transforma o método em uma classe sealed no heap implementando `IEnumerator<object>`, guardando variáveis locais e o estado atual como campos. Chamar `Run()` aloca essa classe no heap gerenciado, e cada `yield return new WaitDelay(...)` gera outra alocação.

---

## Classes Iteradoras no Heap vs. Structs Contíguas

```mermaid
flowchart LR
    C1["CoroutineSequenceInstance"] --> D1["classe heap <Run>d__"]
    D1 --> W1["objeto heap new WaitDelay(...)"]
    S["AbilitySequenceState[5000] (array único de 78 KB)"] --> L["StepAll(Span<AbilitySequenceState>, dt) (0 B/passo)"]
```

Com structs armazenadas inline em um único array, atualizar todas as 5.000 sequências vira uma varredura sequencial sem chamadas virtuais `MoveNext()` nem pointer chasing.

---

## Abordagem Ingênua: Coroutines `IEnumerator`

```csharp
private IEnumerator Run()
{
    Phase = AbilityPhase.Windup;
    yield return new WaitDelay(AbilityConfig.WindupDuration);

    Phase = AbilityPhase.ActiveStrike;
    TotalDamage += BaseDamage;
    yield return new WaitDelay(AbilityConfig.ActiveDuration);

    Phase = AbilityPhase.Recovery;
    TotalDamage += BaseDamage * 0.25f;
    yield return new WaitDelay(AbilityConfig.RecoveryDuration);

    Phase = AbilityPhase.Cooldown;
    yield return new WaitDelay(AbilityConfig.CooldownDuration);

    Phase = AbilityPhase.Completed;
}
```

Cada `Restart()` aloca uma nova instância `<Run>d__` e cada transição aloca um novo `WaitDelay`.

---

## Abordagem Otimizada: Array de Structs `AbilitySequenceState`

```csharp
public static float StepAll(Span<AbilitySequenceState> states, float dt)
{
    float sum = 0f;
    for (int i = 0; i < states.Length; i++)
    {
        ref AbilitySequenceState s = ref states[i];
        if (s.Phase != AbilityPhase.Completed)
        {
            s.Timer -= dt;
            if (s.Timer <= 1e-6f)
            {
                switch (s.Phase)
                {
                    case AbilityPhase.Windup:
                        s.Phase = AbilityPhase.ActiveStrike;
                        s.TotalDamage += s.BaseDamage;
                        s.Timer = AbilityConfig.ActiveDuration;
                        break;
                    case AbilityPhase.ActiveStrike:
                        s.Phase = AbilityPhase.Recovery;
                        s.TotalDamage += s.BaseDamage * 0.25f;
                        s.Timer = AbilityConfig.RecoveryDuration;
                        break;
                    case AbilityPhase.Recovery:
                        s.Phase = AbilityPhase.Cooldown;
                        s.Timer = AbilityConfig.CooldownDuration;
                        break;
                    case AbilityPhase.Cooldown:
                        s.Phase = AbilityPhase.Completed;
                        s.Timer = 0f;
                        break;
                }
            }
        }
        sum += s.TotalDamage;
    }
    return sum;
}
```

---

## Resultados do Benchmark

Medido com BenchmarkDotNet v0.15.8 no .NET 9.0.22 (AMD Ryzen 7 5800X, 5.000 sequências x 60 ticks):

| Método | Média | Razão | Gen0 | Gen1 | Alocado |
|---|---:|---:|---:|---:|---:|
| `CoroutinesCreateAndStep` | 996,3 us | 1,00 | 56,6406 | 40,0391 | 937,52 KB |
| `StructStateMachineCreateAndStep` | 324,5 us | 0,33 | 4,3945 | - | 78,15 KB |

`StructStateMachineCreateAndStep` roda **`3,07x` mais rápido**, reduz a alocação do lote em **`91,66%`**, elimina Gen1 GC e aloca **`0 B`** em `StepAll` e `Reset`.

---

## Armadilhas Comuns

1. **Esquecer `ref` ao indexar o array de structs**: Escrever `var s = states[i];` copia a struct em vez de alterar o elemento original.
2. **Substituir cutscenes raras cedo demais**: Poucas sequências narrativas complexas funcionam muito bem como coroutines quando legibilidade importa mais.
3. **`yield return new WaitForSeconds` escondido**: Mesmo fazendo cache do objeto de espera, cada reinício de coroutine ainda aloca uma classe `<Run>d__`.

---

## Diagnóstico e Profiling

- **BenchmarkDotNet `[MemoryDiagnoser]`**: Evidencia coletas Gen0/Gen1 e a proporção de memória alocada.
- **`GC.GetAllocatedBytesForCurrentThread()`**: Garante `0 B` alocados ao redor de loops `Reset` + `StepAll` em testes unitários.

---

## Resumo

| Abordagem | Alocação do Lote (5.000) | Alocação em Step/Reset | Tempo (60 ticks) |
|---|---:|---:|---:|
| Coroutines `IEnumerator` | 937,52 KB | Tokens no heap | 996,3 us |
| Structs `AbilitySequenceState[]` | 78,15 KB (`-91,66%`) | 0 B | 324,5 us (`3,07x` mais rápido) |
