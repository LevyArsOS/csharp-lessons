# Spatial Hash & Grade Uniforme Zero-Allocation

## Índice

1. [Visão Geral](#visão-geral)
2. [Por que Broadphase $O(n^2)$ Não Escala](#por-que-broadphase-on2-não-escala)
3. [Arquitetura Intrusiva `cellHeads[]` & `bodyNext[]`](#arquitetura-intrusiva-cellheads--bodynext)
4. [Abordagem Ingênua: Força Bruta Todos-contra-Todos](#abordagem-ingênua-força-bruta-todos-contra-todos)
5. [Abordagem Otimizada: `UniformSpatialGrid`](#abordagem-otimizada-uniformspatialgrid)
6. [Resultados do Benchmark](#resultados-do-benchmark)
7. [Armadilhas Comuns](#armadilhas-comuns)
8. [Diagnóstico e Profiling](#diagnóstico-e-profiling)
9. [Resumo](#resumo)

---

## Visão Geral

A detecção de colisão broadphase descarta objetos distantes antes dos testes caros de narrowphase. Testar todos os pares de $N = 5.000$ círculos exige $12.497.500$ checagens por frame, enquanto hashes espaciais ingênuos com `Dictionary<(int, int), List<int>>` alocam listas e fazem boxing a cada frame.

Esta lição compara:

- `CollisionBroadphase.CountPairsBruteForce`: Loop aninhado $O(n^2)$ sobre `ReadOnlySpan<CircleBody>`.
- `UniformSpatialGrid`: Grade 2D uniforme pré-alocada usando dois arrays `int[]` planos (`_cellHeads` e `_bodyNext`) com **0 B** de alocação por frame.

---

## Por que Broadphase $O(n^2)$ Não Escala

Quando corpos se movem todo frame, o broadphase roda a cada tick. Dobrar $N$ quadruplica o trabalho na força bruta ($N = 5.000 \rightarrow 12,5\text{M}$ testes; $N = 10.000 \rightarrow 50\text{M}$ testes). Uma grade uniforme particiona a arena 2D em células quadradas de tamanho `cellSize >= 2 * maxRadius`, garantindo que quaisquer dois círculos sobrepostos estejam na mesma célula ou em uma das 8 vizinhas ($3 \times 3$).

---

## Arquitetura Intrusiva `cellHeads[]` & `bodyNext[]`

Em vez de alocar uma `List<int>` por célula, `UniformSpatialGrid` encadeia os índices em dois arrays planos:

```mermaid
flowchart LR
    H["cellHeads[cell] = headBodyId (ou -1)"] --> B4["bodyNext[4] = 1"]
    B4 --> B1["bodyNext[1] = 0"]
    B1 --> B0["bodyNext[0] = -1 (fim)"]
    Q["Corpo i consulta 3x3 células (cx-1..cx+1, cy-1..cy+1)"] --> H
```

Reconstruir toda a grade custa um `Array.Fill(_cellHeads, -1)` e uma passada $O(n)$ fazendo `_bodyNext[i] = _cellHeads[cell]; _cellHeads[cell] = i;`.

---

## Abordagem Ingênua: Força Bruta Todos-contra-Todos

```csharp
for (int i = 0; i < bodies.Length - 1; i++)
{
    float xi = bodies[i].X;
    float yi = bodies[i].Y;
    float ri = bodies[i].Radius;

    for (int j = i + 1; j < bodies.Length; j++)
    {
        float dx = bodies[j].X - xi;
        float dy = bodies[j].Y - yi;
        float rSum = ri + bodies[j].Radius;
        if (dx * dx + dy * dy <= rSum * rSum)
        {
            count++;
            checksum += (long)i * 100003L + j;
        }
    }
}
```

O código é simples e não aloca memória, mas desperdiça >99% do tempo comparando corpos em lados opostos da arena.

---

## Abordagem Otimizada: `UniformSpatialGrid`

```csharp
public void Rebuild(ReadOnlySpan<CircleBody> bodies)
{
    Array.Fill(_cellHeads, -1);
    for (int i = 0; i < bodies.Length; i++)
    {
        int cx = ClampCell((int)MathF.Floor(bodies[i].X * _invCellSize), _cols);
        int cy = ClampCell((int)MathF.Floor(bodies[i].Y * _invCellSize), _rows);
        int cell = cy * _cols + cx;
        _bodyNext[i] = _cellHeads[cell];
        _cellHeads[cell] = i;
    }
}
```

Durante `CountPairs`, cada corpo `i` percorre sua janela $3 \times 3$ e só testa pares com `j > i`. Filtrar `j > i` evita contagem dupla de `(i, j)` e `(j, i)` sem precisar de `HashSet<(int, int)>`.

---

## Resultados do Benchmark

Medido com BenchmarkDotNet v0.15.8 no .NET 9.0.22 (AMD Ryzen 7 5800X, 5.000 structs `CircleBody`):

| Método | Média | Razão | Alocado |
|---|---:|---:|---:|
| `BruteForce` | 10.782,3 us | 1,00 | - |
| `UniformGrid` | 759,9 us | 0,07 | - |

`UniformGrid` é **14,19x mais rápido** que `BruteForce` com **0 B** alocados por frame.

---

## Armadilhas Comuns

1. **Definir `cellSize < 2 * maxRadius`**: Um círculo grande com centro em `(cx, cy)` pode colidir com outro a duas células de distância, perdendo colisões na busca $3 \times 3$.
2. **Empilhamento degenerado**: Se todos os 5.000 corpos se acumularem na mesma célula, a busca $3 \times 3$ regride para $O(n^2)$ dentro daquela célula.
3. **Esquecer deduplicação `j > i`**: Sem `j > i`, pares na mesma célula ou vizinhas são reportados duas vezes.

---

## Diagnóstico e Profiling

- **`GC.GetAllocatedBytesForCurrentThread()`**: Garante `0` bytes alocados em `Rebuild` + `CountPairs` após aquecimento do JIT.
- **BenchmarkDotNet `[MemoryDiagnoser]`**: Confirma `Allocated: -` junto à redução de `14,19x` na latência.

---

## Resumo

| Abordagem | Complexidade | Alocações por Frame | Média (5.000 corpos) |
|---|---|---|---|
| `BruteForce` | $O(n^2)$ | 0 B | 10.782,3 us |
| `UniformGrid` (intrusivo `head[]` / `next[]`) | $O(n + \text{células})$ | 0 B | 759,9 us (`14,19x` mais rápido) |
