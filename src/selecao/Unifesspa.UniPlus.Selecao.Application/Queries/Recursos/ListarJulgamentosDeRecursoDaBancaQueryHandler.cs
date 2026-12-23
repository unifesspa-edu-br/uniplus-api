namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Wolverine.Attributes;

/// <summary>
/// A lista de julgamentos da banca. O acesso ao ato já foi decidido na borda. Nada é decifrado e nenhum dado da pessoa que
/// recorreu é lido.
/// </summary>
public static class ListarJulgamentosDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<ListarJulgamentosDeRecursoDaBancaResult> Handle(
        ListarJulgamentosDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, IPrazoDeRecursoRepository prazos,
        TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(prazos);
        ArgumentNullException.ThrowIfNull(relogio);
        (IReadOnlyList<JulgamentoDeRecurso> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await julgamentos
            .ListarDaBancaAsync(query.ProcessoSeletivoId, query.BancaId, query.AfterSortKey, query.AfterId, query.Limit, query.Direction, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes = await prazos.ObterPrazosDasDecisoesAsync(
            [.. itens.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)],
            cancellationToken).ConfigureAwait(false);
        DateTimeOffset agora = relogio.GetUtcNow();
        return new([.. itens.Select(julgamento => Item(julgamento, prazoDasDecisoes, agora))], anterior, proximo);
    }

    private static JulgamentoDeRecursoDaBancaDto Item(
        JulgamentoDeRecurso julgamento, IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes, DateTimeOffset agora)
    {
        DateTimeOffset fim = julgamento.Recursos.Max(recurso => prazoDasDecisoes[recurso.DecisaoRecorridaId].FimExclusivo);
        EncaminhamentoDoRecurso atual = julgamento.EncaminhamentoAtual
            ?? throw new InvalidOperationException("O julgamento listado para a banca não tem encaminhamento.");
        return new(
            julgamento.Id,
            ProjecaoDoRecurso.Decisao(julgamento.Contestada),
            atual.EncaminhadoEm,
            fim,
            CodigoComRotulo<SituacaoDoJulgamento>.De(julgamento.SituacaoEm(fim, agora)));
    }
}
