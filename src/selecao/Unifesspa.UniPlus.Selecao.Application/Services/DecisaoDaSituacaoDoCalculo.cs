namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>A situação do cálculo de um item do edital e o que a explica.</summary>
/// <param name="CalculoId">O cálculo vigente; nulo quando não há nenhum.</param>
/// <param name="Desatualizado">Nulo quando não há cálculo.</param>
/// <param name="Causas">O que impede calcular; nula quando as inscrições não foram conferidas.</param>
internal sealed record SituacaoDecidida(SituacaoDaClassificacaoDoItem Situacao, Guid? CalculoId, bool? Desatualizado,
    MotivoDaDesatualizacaoDoCalculo? Motivo, IReadOnlyList<DomainError>? Causas);

/// <summary>É o único lugar que decide a situação do cálculo: vale a primeira condição que se aplica.</summary>
/// <remarks>A situação de resultado já publicado vem antes de todas e ainda não existe.</remarks>
internal static class DecisaoDaSituacaoDoCalculo
{
    /// <param name="ultimo">O cálculo vigente; nulo quando não há nenhum.</param>
    /// <param name="comparado">O motivo é sempre nulo quando não há cálculo.</param>
    /// <param name="confirmadaEmSemCalculo">Quando foi feita a confirmação que espera o cálculo; nulo quando nenhuma espera.</param>
    internal static SituacaoDecidida Decidir(UltimoCalculoDaClassificacao? ultimo, CalculoComparado comparado,
        DateTimeOffset? confirmadaEmSemCalculo, DateTimeOffset instante) => new(
            Situacao(ultimo, comparado, confirmadaEmSemCalculo, instante), ultimo?.Id,
            ultimo is null ? null : comparado.Motivo is not null, comparado.Motivo, comparado.Causas);

    private static SituacaoDaClassificacaoDoItem Situacao(UltimoCalculoDaClassificacao? ultimo, CalculoComparado comparado,
        DateTimeOffset? confirmadaEmSemCalculo, DateTimeOffset instante)
    {
        // Há impedimento.
        if (comparado.Causas is { Count: > 0 })
            return ultimo is null ? SituacaoDaClassificacaoDoItem.CalculoImpedido : Do(ultimo);
        // Os dados são os do último cálculo: nada novo seria gravado.
        if (ultimo is not null && comparado.Motivo is null)
            return Do(ultimo);
        if (confirmadaEmSemCalculo is { } confirmadaEm)
            return PrazoDoCalculoAposAConfirmacao.AindaCorre(confirmadaEm, instante)
                ? SituacaoDaClassificacaoDoItem.EmAndamento
                : SituacaoDaClassificacaoDoItem.NaoConcluida;
        return ultimo is null ? SituacaoDaClassificacaoDoItem.NaoCalculada : Do(ultimo);
    }

    internal static SituacaoDaClassificacaoDoItem Do(UltimoCalculoDaClassificacao calculo) => calculo.Situacao switch
    {
        SituacaoDoCalculo.Concluido => SituacaoDaClassificacaoDoItem.Calculada,
        SituacaoDoCalculo.InterrompidoPorEmpate => SituacaoDaClassificacaoDoItem.InterrompidaPorEmpate,
        _ => throw new ArgumentOutOfRangeException(nameof(calculo), calculo.Situacao, "Situação do cálculo sem correspondente."),
    };
}
