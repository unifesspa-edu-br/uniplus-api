namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O cálculo da classificação que a primeira publicação de um item leva.</summary>
/// <param name="Item">O processo, o item e o ciclo para os quais o cálculo foi feito.</param>
internal sealed record CalculoAPublicar(Guid CalculoId, OcorrenciaDoItemDoEdital Item);

/// <summary>O que a publicação concluiu sobre o cálculo da classificação.</summary>
/// <param name="Recusas">O que impede publicar.</param>
/// <param name="Calculo">
/// Nulo quando a publicação não exige cálculo e quando o cálculo não existe, está desatualizado ou não chegou ao fim. Quando só faltam
/// pareceres ele vem preenchido, para o documento do resultado conferir o que mais há nele.
/// </param>
internal sealed record CalculoNaPublicacaoConferido(IReadOnlyList<FieldError> Recusas, CalculoAPublicar? Calculo = null)
{
    /// <summary>O último cálculo registrado para o item no ciclo, mesmo recusado; nulo quando não há ou não foi procurado.</summary>
    public Guid? UltimoCalculoId { get; init; }

    /// <summary>Verdadeiro quando o item foi lido e não exige cálculo; falso quando a exigência não chegou a ser conferida.</summary>
    public bool NaoExigido { get; init; }

    public static CalculoNaPublicacaoConferido SemCalculo { get; } = new([]);

    public static CalculoNaPublicacaoConferido NaoExigidoPeloItem { get; } = new([]) { NaoExigido = true };

    public static CalculoNaPublicacaoConferido Recusado(params IEnumerable<DomainError> causas) =>
        new([.. causas.Select(static causa => new FieldError(null, causa))]);
}
