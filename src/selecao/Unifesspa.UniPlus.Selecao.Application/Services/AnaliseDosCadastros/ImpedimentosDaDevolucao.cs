namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Diz, a quem conduz a banca e abre o cadastro, o que a devolução recusaria agora pela situação dele. Lê sem bloqueios, pelas mesmas
/// regras da devolução, e não grava nada: quem decide é a devolução.
/// </summary>
public sealed class ImpedimentosDaDevolucao(ConferenciaDaDevolucao conferencia, TimeProvider relogio)
{
    /// <summary>Sem erro e com o valor nulo quando quem lê não conduz a banca: não há devolução a pedir.</summary>
    internal async Task<Result<IReadOnlyList<ImpedimentoDoAtoDto>?>> ListarAsync(AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor,
        CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        if (!leitor.Conduz)
        {
            return Result<IReadOnlyList<ImpedimentoDoAtoDto>?>.Success(null);
        }

        DomainError? encerrada = await conferencia
            .RecusaDaEncerradaAsync(ato, cadastro.Encaminhamento.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return encerrada is null
            ? await PelaSituacaoAsync(ato, cadastro, cancellationToken).ConfigureAwait(false)
            : Como([encerrada]);
    }

    private async Task<Result<IReadOnlyList<ImpedimentoDoAtoDto>?>> PelaSituacaoAsync(
        AtoAutorizadoDaBanca ato, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        Result<SituacaoParaADevolucao> situacao = await conferencia
            .LerSituacaoAsync(ato, cadastro.Encaminhamento, cadastro.Avaliacao, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
        return situacao.IsFailure
            ? Result<IReadOnlyList<ImpedimentoDoAtoDto>?>.Failure(situacao.Error!)
            : Como(situacao.Value!.Recusas(cadastro.Avaliacao));
    }

    private static Result<IReadOnlyList<ImpedimentoDoAtoDto>?> Como(IReadOnlyList<DomainError> recusas) =>
        Result<IReadOnlyList<ImpedimentoDoAtoDto>?>.Success(
            [.. recusas.Select(static recusa => new ImpedimentoDoAtoDto(recusa.Code, recusa.Message))]);
}
