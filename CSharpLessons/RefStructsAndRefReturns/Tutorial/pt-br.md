# `ref struct`, Parâmetros `in` e Retornos `ref`

> Evite cópias silenciosas de structs de 64 bytes e cópias defensivas geradas pelo compilador em loops críticos combinando `readonly struct`, parâmetros `in`, retornos `ref` e views `ref struct`.

## Sumário

- [O Custo Oculto de Structs Grandes](#o-custo-oculto-de-structs-grandes)
- [Cópias Defensivas Explicadas](#cópias-defensivas-explicadas)
- [Views `ref struct` na Stack e Retornos `ref`](#views-ref-struct-na-stack-e-retornos-ref)
- [Análise do Código](#análise-do-código)
- [Armadilhas Comuns](#armadilhas-comuns)
- [Diagnóstico e Verificação](#diagnóstico-e-verificação)
- [Resumo do Benchmark](#resumo-do-benchmark)
- [Principais Lições](#principais-lições)

## O Custo Oculto de Structs Grandes

Um tipo por valor pequeno (4 a 16 bytes) cabe facilmente nos registradores da CPU. Quando uma struct cresce até uma cache line inteira de 64 bytes (por exemplo, uma matriz de transformação com posição, rotação e escala), passá-la por valor copia os 64 bytes inteiros para o stack frame da função chamada sempre que não houver inlining.

```mermaid
flowchart LR
    subgraph Value["Passagem por Valor (cópia de 64 B)"]
        A1["array[i] (64 B)"] -- "copia 64 B" --> A2["cópia na stack"]
    end
    subgraph InRef["in readonly struct (ponteiro de 8 B)"]
        B1["array[i] (64 B)"] -- "passa ref (8 B)" --> B2["leitura direta, sem cópia"]
    end
```

## Cópias Defensivas Explicadas

Para evitar a cópia, muitos adicionam o modificador `in` (`Sum(in MutableTransform64 item)`). Porém, se a struct **não** for declarada como `readonly`, o compilador C# não consegue provar que chamar uma propriedade ou método de instância não vai alterar o estado dela.

Para preservar a imutabilidade prometida pelo `in`, o compilador cria silenciosamente uma variável local oculta na stack, copia todos os 64 bytes para lá e chama o membro sobre essa **cópia defensiva**. Declarar o tipo como `readonly struct` (ou marcar os membros como `readonly`) elimina essas cópias ocultas na origem.

## Views `ref struct` na Stack e Retornos `ref`

- **`ref struct`**: Um tipo por valor restrito à stack (como `Span<T>` ou `TransformSpanView`) que pode armazenar campos `Span<T>` diretamente sem risco de escape para a heap, boxing ou captura em máquinas de estado `async`.
- **Retorno `ref`**: Retornar `ref T` a partir de um buffer (`ref buffer.GetRef(index)`) permite alterar uma struct grande **no local** dentro do array subjacente, sem copiar para fora e sem copiar de volta.

## Análise do Código

Em `CSharpLessons/RefStructsAndRefReturns/Data/TransformTypes.cs`:

```csharp
public readonly struct ReadonlyTransform64
{
    public readonly float M00, M01, M02, M03;
    // ... 16 floats no total (64 bytes, uma cache line)
}

public readonly ref struct TransformSpanView
{
    private readonly ReadOnlySpan<ReadonlyTransform64> _items;
    public TransformSpanView(ReadOnlySpan<ReadonlyTransform64> items) => _items = items;
}
```

- `MutableTransform64`: Uma `struct` mutável de 64 bytes (`Unsafe.SizeOf == 64`). Chamar membros não-`readonly` via `in` pode gerar cópia defensiva.
- `ReadonlyTransform64`: Uma `readonly struct` de 64 bytes com o mesmo layout de `MutableTransform64`, garantindo ausência de cópias defensivas em acessos `in`.
- `TransformSpanView`: Uma `ref struct` encapsulando `ReadOnlySpan<ReadonlyTransform64>` para processamento sequencial seguro e sem alocação.

Em `CSharpLessons/RefStructsAndRefReturns/Data/TransformProcessors.cs`:

- `TransformBuffer`: Mantém um array contíguo e expõe `ref MutableTransform64 GetRef(int index)` para mutação in-place (`TranslateInPlace`).
- `SumPassByValue`, `SumInMutableDefensiveCopy` e `SumInReadonlyRefView`: Comparam as três convenções de chamada sobre os mesmos 50.000 elementos.

## Armadilhas Comuns

1. **Adicionar `in` em struct mutável sem `readonly`**: Você pode acabar pagando tanto a indireção de ponteiro **quanto** uma cópia defensiva oculta de 64 bytes em cada chamada de membro.
2. **Usar `in` em structs pequenas (`<= 16 B`)**: Passar um ponteiro de 8 bytes e desreferenciá-lo costuma ser mais lento do que passar dois campos `float` em registradores.
3. **Tentar guardar uma `ref struct` na heap**: Uma `ref struct` não pode ser campo de uma `class` ou `struct` comum, não pode sofrer boxing e não pode atravessar um `await`.
4. **Esperar a mesma diferença em todo microbenchmark**: Quando o conjunto de dados ultrapassa o cache L2, a largura de banda de memória pode dominar o tempo médio; inspecione o assembly gerado (`--disasm`) para confirmar a eliminação das cópias.

## Diagnóstico e Verificação

Execute os testes unitários (que validam `Unsafe.SizeOf == 64`, paridade numérica, mutação por retorno `ref` e zero alocações na heap) e o benchmark:

```bash
./scripts/check
dotnet run --project CSharpLessons -c Release -- --filter "*RefStructsAndRefReturns*" --job short
dotnet run --project CSharpLessons -c Release -- --filter "*RefStructsAndRefReturns*" --job short --disasm
```

## Resumo do Benchmark

AMD Ryzen 7 5800X, .NET 9.0.22, BenchmarkDotNet v0.15.8 (`--job short`, 50.000 × transforms de 64 B):

| Método | Média | Erro | StdDev | Ratio | Alocado |
|---|---:|---:|---:|---:|---:|
| `PassByValue64B` | 242.1 us | 90.47 us | 4.96 us | 1.00 | - |
| `InMutableDefensiveCopy64B` | 173.5 us | 89.45 us | 4.90 us | 0.72 | - |
| `InReadonlyRefView` | 173.9 us | 22.77 us | 1.25 us | 0.72 | - |

- Passar por referência `in` supera passar 64 bytes por valor (`173.5 us` / `173.9 us` vs `242.1 us`, `~1,39x` mais rápido).
- Os três caminhos alocam `0 B` na heap gerenciada.
- `InReadonlyRefView` garante em tempo de compilação a ausência de cópias defensivas e apresentou menor variância (`StdDev 1.25 us` vs `4.90 us`).

## Principais Lições

- Sempre marque structs passadas com `in` como `readonly struct` (ou marque cada membro acessado como `readonly`).
- Use retornos `ref` (`ref T`) ao modificar structs grandes dentro de arrays contíguos.
- Use views `ref struct` para trafegar fatias baseadas em `Span<T>` em hot paths sem risco de escape para a heap.
- Meça e confira com `--disasm` antes de aplicar `in` em structs pequenas.
