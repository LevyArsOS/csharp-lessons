# Serialização Binária Sem Alocação com `Span<byte>` em C#

## Índice

- [Introdução](#introdução)
- [O Que Realmente Acontece por Baixo dos Panos?](#o-que-realmente-acontece-por-baixo-dos-panos)
- [Passo a Passo do Código](#passo-a-passo-do-código)
  - [1. `JsonSerializer` (Baseline com Alocações no Heap)](#1-jsonserializer-baseline-com-alocações-no-heap)
  - [2. `BinaryPrimitives` sobre `Span<byte>` (Endianness Explícita)](#2-binaryprimitives-sobre-spanbyte-endianness-explícita)
  - [3. `MemoryMarshal.AsBytes` (Cópia em Bloco Blittable)](#3-memorymarshalasbytes-cópia-em-bloco-blittable)
- [Resultados do Benchmark](#resultados-do-benchmark)
- [Armadilhas Comuns e Quando NÃO Usar](#armadilhas-comuns-e-quando-não-usar)
- [Como Diagnosticar Pressão no GC durante Serialização](#como-diagnosticar-pressão-no-gc-durante-serialização)
- [Tabela Resumo Comparativa](#tabela-resumo-comparativa)

---

## Introdução

Replicação multiplayer e gravadores de replay serializam milhares de estados de entidades por tick. Usar `JsonSerializer.SerializeToUtf8Bytes` aloca buffers UTF-8, processa nomes de propriedades e cria novos arrays `EntitySnapshot[]` na leitura (`3,10 MB` por tick de 10.000 entidades).

Gravar diretamente em um `Span<byte>` reutilizável usando **`BinaryPrimitives`** (little-endian explícito) ou **`MemoryMarshal.AsBytes`** (cópia em bloco blittable) elimina **100% das alocações no heap (`0 B`)** e roda **200x a 846x mais rápido**.

---

## O Que Realmente Acontece por Baixo dos Panos?

1. **JSON UTF-8:** Converte `float` e `int` para texto ASCII variável, alocando `3.101.148 B` e disparando coletas Gen0/Gen1/Gen2.
2. **`BinaryPrimitives`:** Lê e grava cada campo em offsets exatos no `Span<byte>` com intrínsecas da CPU sem alocar nada.
3. **`MemoryMarshal.AsBytes`:** Reinterpreta `ReadOnlySpan<EntitySnapshot>` (28 bytes empacotados com `[StructLayout(LayoutKind.Sequential, Pack = 1)]`) como `ReadOnlySpan<byte>` e copia tudo em um único `memcpy` vetorizado.

```mermaid
flowchart LR
    subgraph JSON["Ingênuo: JsonSerializer (13.89 ms, 3.10 MB)"]
        J1["EntitySnapshot[]"] --> J2["Texto UTF-8 + metadados"]
        J2 --> J3["Alocações Gen0/1/2 no GC"]
    end

    subgraph Binary["Otimizado: Span<byte> (0 B alocados)"]
        B1["4 B count + 28 B registros"] --> B2["BinaryPrimitives (69.17 us, LE portável)"]
        B1 --> B3["MemoryMarshal.AsBytes (16.40 us, memcpy)"]
    end
```

---

## Passo a Passo do Código

### 1. `JsonSerializer` (Baseline com Alocações no Heap)

Em [SnapshotSerializer.cs](../Data/SnapshotSerializer.cs), `SerializeJson` e `DeserializeJson` alocam tanto o `byte[]` serializado quanto o `EntitySnapshot[]` decodificado.

### 2. `BinaryPrimitives` sobre `Span<byte>` (Endianness Explícita)

`TryWriteBinaryPrimitives` valida `destination.Length >= GetRequiredBytes(snapshots.Length)` e grava cada campo com `BinaryPrimitives.WriteInt32LittleEndian` e `WriteSingleLittleEndian`, retornando `false` se o buffer for pequeno.

### 3. `MemoryMarshal.AsBytes` (Cópia em Bloco Blittable)

Com `[StructLayout(LayoutKind.Sequential, Pack = 1)]` em [EntitySnapshot.cs](../Data/EntitySnapshot.cs), `TryWriteMemoryMarshal` copia toda a fatia de uma vez:

```csharp
BinaryPrimitives.WriteInt32LittleEndian(destination, snapshots.Length);
MemoryMarshal.AsBytes(snapshots).CopyTo(destination.Slice(HeaderBytes));
```

---

## Resultados do Benchmark

Medido com BenchmarkDotNet no .NET 9.0.22 (`--filter "*ZeroAllocSerialization*" --job short`) para 10.000 `EntitySnapshot`:

| Método | Média | Speedup | Gen0 / Gen1 / Gen2 | Alocado |
|---|---:|---:|---:|---:|
| `JsonRoundTrip` | 13,887.27 us | 1.00x | 531 / 469 / 469 | 3,101,148 B |
| `BinaryPrimitivesSpanRoundTrip` | 69.17 us | 200.77x | 0 / 0 / 0 | **0 B** |
| `MemoryMarshalSpanRoundTrip` | **16.40 us** | **846.68x** | 0 / 0 / 0 | **0 B** |

---

## Armadilhas Comuns e Quando NÃO Usar

- **Endianness com `MemoryMarshal.AsBytes`:** Cópia direta assume mesma ordem de bytes do host (little-endian em x86/ARM64). Prefira `BinaryPrimitives` se precisar de portabilidade big-endian.
- **Padding de struct e `LayoutKind.Auto`:** Sem `[StructLayout(LayoutKind.Sequential, Pack = 1)]`, o CLR pode reordenar campos ou inserir padding indefinido.
- **Versionamento e entradas externas:** Sempre valide `recordCount >= 0` e `source.Length >= GetRequiredBytes(recordCount)`.

---

## Como Diagnosticar Pressão no GC durante Serialização

1. **Verifique `[MemoryDiagnoser]`** para detectar coletas `Gen0`/`Gen1`/`Gen2` durante encode/decode.
2. **Use `GC.GetAllocatedBytesForCurrentThread()` em testes** para garantir `0 B` nos caminhos binários.

---

## Tabela Resumo Comparativa

| Critério | `JsonSerializer` | `BinaryPrimitives` (`Span<byte>`) | `MemoryMarshal.AsBytes` |
|---|---|---|---|
| Memória alocada (10k registros) | 3,101,148 B | **0 B** | **0 B** |
| Tempo médio round-trip | 13,887.27 us | 69.17 us (**200.77x**) | **16.40 us (846.68x)** |
| Segurança de endianness | Texto (UTF-8) | **Little-endian explícito** | Endianness do host |
| Requer struct blittable | Não | Não | **Sim (`Pack = 1`)** |
