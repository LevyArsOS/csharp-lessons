# Loops Paralelos & False Sharing

## Índice

1. [Visão Geral](#visão-geral)
2. [Como Cache Lines Geram False Sharing](#como-cache-lines-geram-false-sharing)
3. [Modelo de Dados e Simulação](#modelo-de-dados-e-simulação)
4. [Abordagem Ingênua: `Parallel.For` por Índice](#abordagem-ingênua-parallelfor-por-índice)
5. [Abordagem Otimizada: Particionamento Contíguo por Faixas](#abordagem-otimizada-particionamento-contíguo-por-faixas)
6. [Resultados do Benchmark](#resultados-do-benchmark)
7. [Armadilhas Comuns](#armadilhas-comuns)
8. [Diagnóstico e Profiling](#diagnóstico-e-profiling)
9. [Resumo](#resumo)

---

## Visão Geral

Adicionar `Parallel.For` em um loop quente de física ou simulação frequentemente deixa o código **mais lento** do que rodar em uma única thread. Quando vários núcleos de CPU escrevem em elementos independentes que compartilham a mesma linha de cache de 64 bytes, o protocolo de coerência de cache força invalidações e recarregamentos constantes entre os núcleos.

Esta lição compara três implementações sobre 200.000 structs `PhysicsBody` (32 bytes cada):

- `UpdateSingleThreaded`: Loop `for` sequencial sem custo de sincronização.
- `UpdateParallelFalseSharing`: `Parallel.For(0, bodies.Length, ...)` ingênuo onde índices vizinhos podem ir para threads diferentes.
- `UpdateParallelRangePartitioned`: `Partitioner.Create(0, bodies.Length, chunkSize)` atribuindo blocos contíguos de 4.096 elementos por worker.

---

## Como Cache Lines Geram False Sharing

CPUs x86-64 modernas transferem memória entre a RAM e os caches L1/L2 em **linhas de cache fixas de 64 bytes**, nunca em structs isoladas. Uma struct `PhysicsBody` de 32 bytes coloca dois elementos consecutivos (`bodies[i]` e `bodies[i + 1]`) dentro da mesma linha de 64 bytes.

```mermaid
flowchart LR
    subgraph CacheLine["Linha de Cache Compartilhada de 64 Bytes (bodies[0] + bodies[1])"]
        B0["bodies[0] (32 B)"]
        B1["bodies[1] (32 B)"]
    end
    C0["Cache L1 Core 0"] -- "Escreve bodies[0] (Invalida Core 1)" --> B0
    C1["Cache L1 Core 1"] -- "Escreve bodies[1] (Invalida Core 0)" --> B1
    R0["Range Partitioner (4.096 bodies = 128 KB/bloco)"] --> C2["Core 0 possui [0..4095]"]
    R0 --> C3["Core 1 possui [4096..8191]"]
```

No `Parallel.For` ingênuo, dois núcleos escrevendo em `bodies[i]` e `bodies[i + 1]` provocam **ping-pong de linha de cache** (transições MESI Modified/Invalid), mesmo sem haver race condition lógica no código C#. Com particionamento por faixa (`chunkSize = 4096`), cada worker recebe uma fatia contígua de 128 KB (2.048 linhas de cache), eliminando contenção no interior dos blocos.

---

## Modelo de Dados e Simulação

Cada corpo é um value type de 32 bytes (`8 * float`) armazenado de forma contígua em um array `PhysicsBody[]`:

```csharp
public struct PhysicsBody
{
    public float X, Y, Z, Vx, Vy, Vz, Mass, Drag;
}
```

Cada atualização integra a velocidade com gravidade e arrasto e avança a posição por `dt`:

```csharp
public static void UpdateSingleThreaded(PhysicsBody[] bodies, float dt)
{
    for (int i = 0; i < bodies.Length; i++)
    {
        ref PhysicsBody b = ref bodies[i];
        float damping = 1f - b.Drag * dt;
        b.Vx *= damping;
        b.Vy = (b.Vy - 9.81f * dt) * damping;
        b.Vz *= damping;
        b.X += b.Vx * dt;
        b.Y += b.Vy * dt;
        b.Z += b.Vz * dt;
    }
}
```

Usar `ref PhysicsBody b = ref bodies[i]` atualiza a struct no próprio array sem copiar 32 bytes ida e volta na stack.

---

## Abordagem Ingênua: `Parallel.For` por Índice

```csharp
public static void UpdateParallelFalseSharing(PhysicsBody[] bodies, float dt)
{
    Parallel.For(0, bodies.Length, i =>
    {
        ref PhysicsBody b = ref bodies[i];
        float damping = 1f - b.Drag * dt;
        b.Vx *= damping;
        b.Vy = (b.Vy - 9.81f * dt) * damping;
        b.Vz *= damping;
        b.X += b.Vx * dt;
        b.Y += b.Vy * dt;
        b.Z += b.Vz * dt;
    });
}
```

Por que essa abordagem perde desempenho:

1. **Despacho granular de delegate**: Cada iteração passa pelo delegate e pelo escalonamento dinâmico, podendo entregar índices próximos a threads diferentes.
2. **Contenção de cache line**: Sempre que threads escrevem em structs vizinhas (`bodies[i]` e `bodies[i + 1]`), o hardware trava ambos os núcleos esperando coerência de cache.
3. **Zero race lógica, alta contenção física**: O resultado numérico é idêntico ao loop sequencial, mas o throughput despenca mais de 5x.

---

## Abordagem Otimizada: Particionamento Contíguo por Faixas

```csharp
public static void UpdateParallelRangePartitioned(
    PhysicsBody[] bodies,
    float dt,
    int chunkSize = 4096)
{
    if (chunkSize <= 0)
        throw new ArgumentOutOfRangeException(nameof(chunkSize));
    if (bodies.Length == 0)
        return;

    var partitioner = Partitioner.Create(0, bodies.Length, chunkSize);
    Parallel.ForEach(partitioner, range =>
    {
        for (int i = range.Item1; i < range.Item2; i++)
        {
            ref PhysicsBody b = ref bodies[i];
            float damping = 1f - b.Drag * dt;
            b.Vx *= damping;
            b.Vy = (b.Vy - 9.81f * dt) * damping;
            b.Vz *= damping;
            b.X += b.Vx * dt;
            b.Y += b.Vy * dt;
            b.Z += b.Vz * dt;
        }
    });
}
```

Principais ganhos de `Partitioner.Create(0, bodies.Length, chunkSize)`:

1. **Posse exclusiva de cache lines**: Um `chunkSize` de `4096` alinha cada fatia a 128 KB, mantendo 2.048 linhas de cache privadas a um único núcleo.
2. **Hardware prefetching**: O loop interno `for (int i = range.Item1; i < range.Item2; i++)` lê e escreve sequencialmente em L1/L2, aproveitando o prefetcher da CPU.
3. **Custo de despacho amortizado**: Em vez de 200.000 chamadas de delegate, o `Parallel.ForEach` agenda cerca de 49 tuplas de faixa.

---

## Resultados do Benchmark

Medido com BenchmarkDotNet v0.15.8 no .NET 9.0.22 (AMD Ryzen 7 5800X, 8 núcleos físicos / 16 lógicos) para 200.000 structs `PhysicsBody`:

| Método | Média | Razão | Alocado |
|---|---:|---:|---:|
| `UpdateSingleThreaded` | 631,3 us | 1,00 | - |
| `UpdateParallelFalseSharing` | 3.194,4 us | 5,06 | 4.648 B |
| `UpdateParallelRangePartitioned` | 475,3 us | 0,75 | 4.536 B |

`UpdateParallelRangePartitioned` é **6,72x mais rápido** que `UpdateParallelFalseSharing` e **1,33x mais rápido** que `UpdateSingleThreaded`.

---

## Armadilhas Comuns

1. **Paralelizar arrays pequenos**: Para menos de ~10.000 elementos baratos, acordar threads do pool e alocar estado do `Parallel.ForEach` (~4,5 KB) custa mais do que o loop sequencial.
2. **Usar `chunkSize` muito pequeno**: Valores como `1` ou `2` recriam false sharing nas bordas de cada bloco. Mantenha blocos bem acima de 64 bytes (tipicamente 1.024–8.192 elementos).
3. **Acumuladores mutáveis compartilhados**: Capturar um `float sum` ou `int count` compartilhado dentro da lambda paralela causa data race e bounce de cache line; prefira acumuladores locais por thread.

---

## Diagnóstico e Profiling

- **BenchmarkDotNet**: Compare sequencial vs `Parallel.For` vs `Partitioner.Create` com `[MemoryDiagnoser]` para validar ganho real e alocações de despacho.
- **`perf stat` (Linux)**: Observe `L1-dcache-load-misses` e `LLC-store-misses`; false sharing gera alto tráfego de invalidação mesmo com conjunto de dados pequeno.
- **`dotnet-counters`**: Monitore a fila do `System.Threading.ThreadPool` e uso de CPU para detectar oversubscription ou particionamento ruim.

---

## Resumo

| Técnica | Throughput | Comportamento de Cache | Quando Usar |
|---|---|---|---|
| `for` sequencial | Baseline (`631,3 us`) | Prefetching completo em L1/L2, zero sync | Arrays pequenos/médios (< ~50 mil itens baratos) |
| `Parallel.For` ingênuo | `5,06x` mais lento (`3.194,4 us`) | False sharing severo em linhas de 64 B | Nunca em structs adjacentes pequenas |
| `Partitioner.Create` | `6,72x` mais rápido que ingênuo (`475,3 us`) | Cache lines privadas por núcleo e prefetch | Arrays grandes (`>= 100 mil` itens ou cálculo pesado) |
