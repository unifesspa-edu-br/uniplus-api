namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>
/// O cálculo de um dado do candidato a partir de outros, como o documento o traz: o código do dado calculado e as regras na ordem do
/// documento, que é a ordem de avaliação.
/// </summary>
public sealed record CalculoNoDocumento(int PosicaoNoDocumento, string? CodigoDoDado)
{
    public IReadOnlyList<RegraDoCalculoNoDocumento> Regras { get; init; } = [];
}

/// <summary>
/// Uma regra do cálculo: o valor que contribui e as alternativas de condições em que vale. Nulo em <c>Quando</c> quer dizer que o
/// documento não traz condição.
/// </summary>
public sealed record RegraDoCalculoNoDocumento(int PosicaoNoDocumento, string? Contribui, IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? Quando);

/// <summary>A data a que os dados do candidato se referem: o tipo, a data (AAAA-MM-DD) e a fase pela chave, como foram escritos. O rótulo do tipo é só de leitura.</summary>
public sealed record ReferenciaTemporalNoDocumento(string? Tipo, string? Data, string? FaseChave);
