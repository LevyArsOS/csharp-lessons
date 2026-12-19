# `ArrayPool<T>.Shared` para Buffers Temporários Sem Alocação em C#

## Índice

- [Introdução](#introdução)
- [O Que Realmente Acontece por Baixo dos Panos?](#o-que-realmente-acontece-por-baixo-dos-panos)
- [Passo a Passo do Código](#passo-a-passo-do-código)
  - [Abordagem Ingênua: `new int[]` por Consulta](#abordagem-ingênua-new-int-por-consulta)
  - [Abordagem Otimizada: `ArrayPool<int>.Shared` + `Span<int>`](#abordagem-otimizada-arraypoolintshared--spanint)
- [Resultados do Benchmark](#resultados-do-benchmark)
- [Armadilhas Comuns e Quando NÃO Usar](#armadilhas-comuns-e-quando-não-usar)
- [Como Diagnosticar Pressão de Buffers Temporários no GC](#como-diagnosticar-pressão-de-buffers-temporários-no-gc)
- [Tabela Resumo Comparativa](#tabela-resumo-comparativa)

---

## Introdução

Consultas de pathfinding (BFS, Dijkstra, A*) precisam de arrays temporários para distâncias visitadas e fila de fronteira. Alocar `new int[4096]` duas vezes por busca em 1.000 consultas gera **23,96 MB** de lixo no heap, disparando coletas Gen0 e Gen1 com variação de frame time.

`ArrayPool<T>.Shared` permite alugar arrays reutilizáveis de buckets em potência de dois, fatiá-los com `.AsSpan(0, cellCount)` e devolvê-los em um bloco `finally` com **0 B** alocados em regime estável.

---

## O Que Realmente Acontece por Baixo dos Panos?

`ArrayPool<T>.Shared` mantém caches locais por thread e buckets compartilhados em potência de dois (`16`, `32`, ..., `4096`, `8192`, ...).
- `Rent(4096)` retorna um array de tamanho `>= 4096` (podendo conter **dados antigos** de outro uso).
- Fatiar `.AsSpan(0, cellCount)` evita acessar elementos extras além de `cellCount`.
- Devolver no `finally` garante o retorno mesmo em caso de exceção.

```mermaid
flowchart LR
    subgraph Naive["Ingênuo: new int[] por Consulta (23,96 MB / 1k buscas)"]
        N1["Busca i"] --> N2["new int[4096] x 2"]
        N2 --> N3["Coletas Gen0 / Gen1 no GC"]
    end

    subgraph Optimized["Otimizado: ArrayPool<int>.Shared (0 B)"]
        O1["Rent(4096) do bucket"] --> O2["Fatia .AsSpan(0, 4096) + Fill(-1)"]
        O2 --> O3["Executa BFS"]
        O3 --> O4["finally: Return(raw)"]
    end
```

---

## Passo a Passo do Código

### Abordagem Ingênua: `new int[]` por Consulta

Em [GridPathfinder.cs](../Data/GridPathfinder.cs), `FindShortestPathNaive` aloca `new int[cellCount]` para `distances` e `queue` a cada chamada (`23.955.680 B` em 1.000 buscas).

### Abordagem Otimizada: `ArrayPool<int>.Shared` + `Span<int>`

`FindShortestPathPooled` aluga os dois buffers, fatia `distances` para `cellCount`, inicializa apenas a fatia usada com `distances.Fill(-1)` e devolve no `finally`:

```csharp
int[] distancesRaw = ArrayPool<int>.Shared.Rent(cellCount);
int[] queueRaw = ArrayPool<int>.Shared.Rent(cellCount);
try
{
    Span<int> distances = distancesRaw.AsSpan(0, cellCount);
    distances.Fill(-1);
    Span<int> queue = queueRaw.AsSpan(0, cellCount);
    return RunBfs(grid, startIndex, goalIndex, distances, queue);
}
finally
{
    ArrayPool<int>.Shared.Return(distancesRaw);
    ArrayPool<int>.Shared.Return(queueRaw);
}
```

---

## Resultados do Benchmark

Medido com BenchmarkDotNet no .NET 9.0.22 (`--filter "*ArrayPool*" --job short`) em 1.000 buscas BFS em grid `64x64`:

| Método | Média | StdDev | Gen0 / Gen1 | Alocado |
|---|---:|---:|---:|---:|
| `PathfindNaiveAllocations` | 10.634 ms | 0.4403 ms | 1421.88 / 78.13 | 23,955,680 B |
| `PathfindArrayPoolShared` | **8.995 ms** | **0.0670 ms** | **0 / 0** | **0 B** |

---

## Armadilhas Comuns e Quando NÃO Usar

- **Tamanho maior que o pedido:** `Rent(1000)` devolve um array de `1024`. Sempre fatie `.AsSpan(0, exactCount)` e nunca use `rented.Length`.
- **Dados residuais:** Arrays alugados **não** vêm zerados. Sempre inicialize a fatia (`distances.Fill(-1)`).
- **Double return ou uso após `Return`:** Nunca acesse o array após `Return()` e nunca devolva duas vezes.
- **Mantenha `clearArray: false` para primitivos:** `distances.Fill(-1)` já inicializa a fatia em uma passagem; `clearArray: true` só é necessário para referências de objetos.

---

## Como Diagnosticar Pressão de Buffers Temporários no GC

1. **Verifique `[MemoryDiagnoser]`** para identificar contagens altas de `Gen0`/`Gen1` e megabytes alocados.
2. **Use `GC.GetAllocatedBytesForCurrentThread()` em testes** após aquecer o pool para garantir `0 B`.

---

## Tabela Resumo Comparativa

| Critério | `new int[]` por Consulta | `ArrayPool<int>.Shared` + `Span<int>` |
|---|---|---|
| Memória alocada (1.000 buscas) | 23,955,680 B | **0 B (após warmup)** |
| Coletas de GC (Gen0 / Gen1) | 1421.88 / 78.13 | **0 / 0** |
| Tempo médio e variação (`StdDev`) | 10.634 ms (0.4403 ms) | **8.995 ms (0.0670 ms)** |
| Ciclo de vida | Chamada única | Rent -> `try/finally` Return |
