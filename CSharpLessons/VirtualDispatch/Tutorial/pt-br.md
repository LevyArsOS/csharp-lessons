# Despacho Virtual vs. Lotes Genéricos de Structs em C#

## Índice

- [Introdução](#introdução)
- [O Que Realmente Acontece por Baixo dos Panos?](#o-que-realmente-acontece-por-baixo-dos-panos)
- [Passo a Passo do Código](#passo-a-passo-do-código)
  - [1. Chamadas Virtuais em `EnemyBase[]` Embaralhado (Ingênuo)](#1-chamadas-virtuais-em-enemybase-embaralhado-ingênuo)
  - [2. `switch` de Enum em `EnemyData[]` Contíguo](#2-switch-de-enum-em-enemydata-contíguo)
  - [3. Lotes Homogêneos com `where TBehavior : struct`](#3-lotes-homogêneos-com-where-tbehavior--struct)
- [Resultados do Benchmark](#resultados-do-benchmark)
- [Armadilhas Comuns e Quando NÃO Usar](#armadilhas-comuns-e-quando-não-usar)
- [Como Diagnosticar Gargalos de Despacho Virtual](#como-diagnosticar-gargalos-de-despacho-virtual)
- [Tabela Resumo Comparativa](#tabela-resumo-comparativa)

---

## Introdução

Código orientado a objetos clássico armazena inimigos em um array polimórfico `EnemyBase[]` e chama `enemies[i].Step(dt)` no loop de frame. Embora seja flexível, misturar instâncias de `MeleeEnemy`, `RangedEnemy`, `TankEnemy` e `SwarmEnemy` gera três penalidades acumuladas: pointer chasing em objetos espalhados no heap, chamadas indiretas via vtable (ou falhas de Guarded Devirtualization) e bloqueio de inlining pelo JIT.

Esta lição compara o despacho `virtual` embaralhado contra `switch` por enum em `EnemyData[]` contíguo e lotes homogêneos `where TBehavior : struct, IEnemyBehavior` em **20.000 entidades**.

---

## O Que Realmente Acontece por Baixo dos Panos?

1. **`EnemyBase[]` Polimórfico:** Cada elemento é uma referência de 8 bytes apontando para um objeto no heap com cabeçalho de 16 bytes (`SyncBlock` + `MethodTable*`). Cada `Step(dt)` lê a `MethodTable`, consulta a vtable e faz um `call` indireto. Com 4 tipos intercalados, o BTB da CPU e o Guarded Devirtualization do RyuJIT erram com frequência.
2. **`UpdateBatch<TBehavior>` Homogêneo:** Como `TBehavior` tem restrição `struct`, o RyuJIT gera código nativo especializado para cada comportamento e aplica **inlining direto de `Step()`** dentro do loop sem desvios.

```mermaid
flowchart LR
    subgraph Naive["Ingênuo: EnemyBase[] Embaralhado"]
        N1["Referência enemies[i]"] --> N2["Objeto no heap + MethodTable*"]
        N2 --> N3["Chamada indireta via vtable"]
    end

    subgraph Optimized["Otimizado: Lote Genérico de Struct"]
        O1["Span contíguo de EnemyData"] --> O2["UpdateBatch<MeleeBehavior>"]
        O2 --> O3["Loop com inlining pelo JIT (0 desvios)"]
    end
```

---

## Passo a Passo do Código

### 1. Chamadas Virtuais em `EnemyBase[]` Embaralhado (Ingênuo)

Em [EnemyBase.cs](../Data/EnemyBase.cs), quatro subclasses `sealed` sobrescrevem `Step(float dt)`. Mesmo com `sealed`, misturar os tipos em `EnemyBase[]` impede a desvirtualização estática.

### 2. `switch` de Enum em `EnemyData[]` Contíguo

Em [EnemyData.cs](../Data/EnemyData.cs), `EnemyData` agrupa todos os campos em um value type com uma tag `EnemyKind`. Percorrer `Span<EnemyData>` elimina pointer chasing (`77.51 us` vs `102.75 us`), embora o `switch` ainda tenha ramificação por entidade.

### 3. Lotes Homogêneos com `where TBehavior : struct`

Agrupar entidades por arquétipo em fatias contíguas permite que `UpdateBatch<TBehavior>` elimine tanto o pointer chasing quanto os desvios por entidade:

```csharp
public static double UpdateBatch<TBehavior>(Span<EnemyData> enemies, float dt)
    where TBehavior : struct, IEnemyBehavior
{
    double threat = 0.0;
    TBehavior behavior = default;
    for (int i = 0; i < enemies.Length; i++)
    {
        threat += behavior.Step(ref enemies[i], dt);
    }
    return threat;
}
```

---

## Resultados do Benchmark

Medido com BenchmarkDotNet no .NET 9.0.22 (`--filter "*VirtualDispatch*" --job short`) para 20.000 entidades:

| Método | Média | StdDev | Speedup | Alocado |
|---|---:|---:|---:|---:|
| `ShuffledVirtualDispatch` | 102.75 us | 15.344 us | 1.00x | 0 B |
| `ContiguousEnumSwitch` | 77.51 us | 5.728 us | 1.33x | 0 B |
| `HomogeneousGenericStructBatches` | **52.67 us** | **0.457 us** | **1.95x** | 0 B |

---

## Armadilhas Comuns e Quando NÃO Usar

- **NÃO remova `virtual` de código frio de UI, missões ou editor:** Hierarquias polimórficas são muito mais fáceis de estender quando rodam poucas vezes por segundo.
- **Evite boxing de `IEnemyBehavior`:** Passar uma `struct` para um parâmetro não genérico `IEnemyBehavior` gera alocação no heap. Use sempre `<TBehavior> where TBehavior : struct, IEnemyBehavior`.
- **Evite inflar `EnemyData`:** Mantenha a struct compacta ou separe arquétipos em arrays próprios quando tiverem campos distintos.

---

## Como Diagnosticar Gargalos de Despacho Virtual

1. **Inspecione o assembly gerado com `--disasm`:** Procure instruções `call rax` ou comparações de `MethodTable` em loops quentes.
2. **Meça `branch-misses` com `perf stat`** quando tipos polimórficos são instanciados em ordem aleatória.

---

## Tabela Resumo Comparativa

| Critério | `EnemyBase[]` Embaralhado | `switch` de Enum Contíguo | Lote `where T : struct` |
|---|---|---|---|
| Layout de memória | Objetos espalhados no heap | `EnemyData[]` contíguo | `Span<EnemyData>` contíguo |
| Mecanismo de chamada | Vtable indireta / GDV | `switch` + braços inlined | **100% JIT-inlined** |
| Tempo médio (20k entidades) | 102.75 us | 77.51 us (1.33x) | **52.67 us (1.95x)** |
| Variância (`StdDev`) | 15.344 us | 5.728 us | **0.457 us** |
