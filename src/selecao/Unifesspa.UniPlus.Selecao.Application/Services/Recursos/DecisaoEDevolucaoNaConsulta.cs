namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Junta à consulta a decisão do recurso e a última devolução, com as justificativas decifradas e sem autoria. Chame depois de
/// conferir a autorização.
/// </summary>
internal static class DecisaoEDevolucaoNaConsulta
{
    internal static async Task<JulgamentoDeRecursoParaABancaDto> IncluirAsync(
        JulgamentoDeRecursoParaABancaDto consulta, JulgamentoDeRecurso julgamento, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivosDaVersao,
        ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken) => consulta with
        {
            DecisaoDoRecurso = await DecisaoAsync(julgamento, motivosDaVersao, cifrador, cancellationToken).ConfigureAwait(false),
            UltimaDevolucao = await DevolucaoAsync(julgamento, cifrador, cancellationToken).ConfigureAwait(false),
        };

    private static async Task<DecisaoDoRecursoDto?> DecisaoAsync(JulgamentoDeRecurso julgamento,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivosDaVersao, ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken)
    {
        if (julgamento.Decisao is not { } decisao) { return null; }
        MotivoDeDecisaoDoProcesso motivo = julgamento.MotivosAceitos(motivosDaVersao)
            .Single(aceito => aceito.MotivoDeDecisaoOrigemId == decisao.MotivoId);
        return new(
            CodigoComRotulo<SentidoDoMotivo>.De(decisao.Sentido),
            new(motivo.MotivoDeDecisaoOrigemId, motivo.Descricao),
            (await cifrador.DecifrarAsync(decisao.Justificativa, cancellationToken).ConfigureAwait(false)).ParaTexto(),
            decisao.DecididaEm);
    }

    private static async Task<DevolucaoDaPropostaNoJulgamentoDto?> DevolucaoAsync(
        JulgamentoDeRecurso julgamento, ICifradorDeTextoSensivel cifrador, CancellationToken cancellationToken) =>
        julgamento.UltimaDevolucao is { } devolucao
            ? new((await cifrador.DecifrarAsync(devolucao.Justificativa, cancellationToken).ConfigureAwait(false)).ParaTexto(),
                devolucao.DevolvidaEm)
            : null;
}
