namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que, na situação do cadastro, recusa votar, contar os votos ou registrar o parecer da votação: as mesmas recusas e a mesma
/// conferência do parecer de quem avalia sozinho.
/// </summary>
public sealed class SituacaoDoCadastroNaVotacao(ConferenciaDoEstadoParaOParecer conferencia, ConferenciaDaInscricaoDoCadastro inscricao,
    ILeitorDosEnviosDasInscricoes leitorDosEnvios)
{
    /// <summary>Se algum formulário foi enviado nesta convocação, para quem não precisa ler os documentos.</summary>
    internal async Task<bool> EnviouNestaConvocacaoAsync(EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken)
    {
        EnviosDasInscricoes envios = await leitorDosEnvios
            .ListarAsync([encaminhamento.InscricaoId], cancellationToken).ConfigureAwait(false);
        return envios.ComprovantesDaConvocacao(encaminhamento.InscricaoId, encaminhamento.ConvocacaoId).Any();
    }

    /// <summary>
    /// As recusas de votar: as de <see cref="RecusasAsync"/> e a da falta registrada. A falta fica fora daquelas porque a consulta da
    /// votação as mostra, e não deve revelar a presença de quem foi convocado.
    /// </summary>
    internal async Task<Result<IReadOnlyList<FieldError>>> RecusasParaVotarAsync(AtoAutorizadoDaBanca ato,
        EncaminhamentoDaConvocacao encaminhamento, Guid avaliacaoId, bool enviou, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<FieldError>> daSituacao = await RecusasAsync(ato, encaminhamento, enviou, instante, cancellationToken)
            .ConfigureAwait(false);
        return daSituacao.IsFailure
            ? daSituacao
            : Result<IReadOnlyList<FieldError>>.Success(await conferencia
                .ComARecusaDaFaltaAsync(daSituacao.Value!, avaliacaoId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>As recusas, todas juntas. Falha quando a configuração, a publicação ou o prazo de envio não podem ser lidos.</summary>
    internal async Task<Result<IReadOnlyList<FieldError>>> RecusasAsync(AtoAutorizadoDaBanca ato,
        EncaminhamentoDaConvocacao encaminhamento, bool enviou, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<SituacaoParaOParecer> situacao = await conferencia
            .LerSituacaoAsync(ato, encaminhamento, instante, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<IReadOnlyList<FieldError>>.Failure(situacao.Error!);
        }

        DomainError? cancelada = await inscricao
            .RecusaDaCanceladaAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<FieldError>>.Success(
            SituacaoParaOParecer.JuntasComAInscricaoCancelada(situacao.Value!.RecusasNaVotacao(enviou), cancelada));
    }
}
