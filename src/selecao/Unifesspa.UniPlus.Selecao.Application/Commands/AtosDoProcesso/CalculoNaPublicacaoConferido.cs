namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O cálculo da classificação que a primeira publicação de um item leva.</summary>
/// <param name="Item">O processo, o item e o ciclo para os quais o cálculo foi feito.</param>
internal sealed record CalculoAPublicar(Guid CalculoId, OcorrenciaDoItemDoEdital Item);

/// <summary>O que a publicação concluiu sobre o cálculo da classificação.</summary>
/// <param name="Recusas">O que impede publicar.</param>
/// <param name="Calculo">Nulo quando há recusa e quando a publicação não exige cálculo.</param>
internal sealed record CalculoNaPublicacaoConferido(IReadOnlyList<FieldError> Recusas, CalculoAPublicar? Calculo = null)
{
    public static CalculoNaPublicacaoConferido SemCalculo { get; } = new([]);

    public static CalculoNaPublicacaoConferido Recusado(params IEnumerable<DomainError> causas) =>
        new([.. causas.Select(static causa => new FieldError(null, causa))]);
}
