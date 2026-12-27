namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Wolverine.Attributes;

/// <summary>
/// A lista de julgamentos da banca. O acesso ao ato já foi decidido na borda. Os julgamentos que a banca não pode julgar ficam
/// de fora. Nada é decifrado, e da pessoa que recorreu só a inscrição é usada, para essa conferência.
/// </summary>
public static class ListarJulgamentosDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<ListarJulgamentosDeRecursoDaBancaResult> Handle(
        ListarJulgamentosDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, IPrazoDeRecursoRepository prazos,
        MontagemDaAtuacaoNoJulgamento montagem, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(prazos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(relogio);
        DateTimeOffset agora = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        IReadOnlyList<JulgamentoDeRecurso> daBanca = await julgamentos
            .ListarEncaminhadosABancaAsync(query.ProcessoSeletivoId, query.BancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos = await montagem
            .ConferirImpedimentoAsync(query.BancaId, daBanca, agora, cancellationToken).ConfigureAwait(false);
        PaginaDeJulgamentos pagina = await julgamentos.ListarDaBancaAsync(query.ProcessoSeletivoId, query.BancaId,
            Filtro(query, daBanca, impedimentos, agora), query.Pagina, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<JulgamentoDeRecursoDaBancaDto> itens = await ItensAsync(
            query, pagina, impedimentos, prazos, montagem, agora, cancellationToken).ConfigureAwait(false);
        return new(itens, pagina.Anterior, pagina.Proximo, pagina.Total);
    }

    private static FiltroDaListaDeJulgamentos Filtro(ListarJulgamentosDeRecursoDaBancaQuery query,
        IReadOnlyList<JulgamentoDeRecurso> daBanca, IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos, DateTimeOffset agora) =>
        new(query.Situacao, agora)
        {
            SoEstes = [.. daBanca.Select(static julgamento => julgamento.Id)
                .Where(id => impedimentos.GetValueOrDefault(id) != ImpedimentoDaBanca.Impedida)],
        };

    // A situação vale no instante da primeira página; com quem está o recurso, como está agora.
    private static async Task<IReadOnlyList<JulgamentoDeRecursoDaBancaDto>> ItensAsync(
        ListarJulgamentosDeRecursoDaBancaQuery query, PaginaDeJulgamentos pagina,
        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos, IPrazoDeRecursoRepository prazos,
        MontagemDaAtuacaoNoJulgamento montagem, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes = await prazos.ObterPrazosDasDecisoesAsync(
            [.. pagina.Itens.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)],
            cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> deUmaSoPessoa = await montagem.ListarVersoesDeUmaSoPessoaAsync(query.ProcessoSeletivoId, query.BancaId,
            pagina.Itens.Select(static julgamento => Encaminhamento(julgamento).VersaoRegenteId), cancellationToken).ConfigureAwait(false);
        Guid? designacaoId = deUmaSoPessoa.Count == 0
            ? null
            : await montagem.ObterDesignacaoDeQuemAtuaAsync(query.BancaId, agora, cancellationToken).ConfigureAwait(false);
        return
        [
            .. pagina.Itens.Select(julgamento => ComAtribuicao(Item(julgamento, prazoDasDecisoes, pagina.Instante,
                impedimentos.GetValueOrDefault(julgamento.Id) == ImpedimentoDaBanca.Nenhum
                    && deUmaSoPessoa.Contains(Encaminhamento(julgamento).VersaoRegenteId)), julgamento, designacaoId)),
        ];
    }

    private static JulgamentoDeRecursoDaBancaDto Item(JulgamentoDeRecurso julgamento,
        IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida> prazoDasDecisoes, DateTimeOffset instante, bool umaSoPessoaDecide)
    {
        DateTimeOffset fim = julgamento.FimDoPrazo(prazoDasDecisoes);
        return new(
            julgamento.Id,
            ProjecaoDoRecurso.Decisao(julgamento.Contestada),
            Encaminhamento(julgamento).EncaminhadoEm,
            fim,
            CodigoComRotulo<SituacaoDoJulgamento>.De(julgamento.SituacaoEm(fim, instante)),
            umaSoPessoaDecide);
    }

    private static JulgamentoDeRecursoDaBancaDto ComAtribuicao(
        JulgamentoDeRecursoDaBancaDto item, JulgamentoDeRecurso julgamento, Guid? designacaoId) =>
        item.DecididoPorUmaPessoa
            ? item with
            {
                Atribuicao = new(CodigoComRotulo<SituacaoDaAtribuicaoDoRecurso>.De(julgamento.SituacaoDaAtribuicaoPara(designacaoId))),
            }
            : item;

    private static EncaminhamentoDoRecurso Encaminhamento(JulgamentoDeRecurso julgamento) =>
        julgamento.EncaminhamentoAtual
            ?? throw new InvalidOperationException("O julgamento listado para a banca não tem encaminhamento.");
}
