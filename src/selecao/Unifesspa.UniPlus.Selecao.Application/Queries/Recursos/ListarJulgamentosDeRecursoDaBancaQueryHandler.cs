namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Wolverine.Attributes;

/// <summary>
/// A lista de julgamentos da banca. O acesso ao ato já foi decidido na borda. Os julgamentos que a banca não pode julgar ficam
/// de fora. Cada inscrição da página é registrada antes de se ler quem recorreu (ADR-0153).
/// </summary>
public static class ListarJulgamentosDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ListarJulgamentosDeRecursoDaBancaResult>> Handle(
        ListarJulgamentosDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem,
        AcessoAoJulgamentoDaBanca acesso, TimeProvider relogio, DadosProtegidosDoJulgamento protegidos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(protegidos);
        Result<DecisaoPermitida> decidido = await acesso
            .DecidirAsync(query.ProcessoSeletivoId, query.AtoAutorizado, cancellationToken).ConfigureAwait(false);
        return decidido.IsFailure
            ? Result<ListarJulgamentosDeRecursoDaBancaResult>.Failure(decidido.Error!)
            : Result<ListarJulgamentosDeRecursoDaBancaResult>.Success(await ListarAsync(query, decidido.Value!,
                (julgamentos, montagem, acesso, protegidos), relogio.GetUtcNow().TruncadoEmMicrossegundos(), cancellationToken)
                .ConfigureAwait(false));
    }

    private static async Task<ListarJulgamentosDeRecursoDaBancaResult> ListarAsync(
        ListarJulgamentosDeRecursoDaBancaQuery query, DecisaoPermitida exercida,
        (IJulgamentosDeRecurso Julgamentos, MontagemDaAtuacaoNoJulgamento Montagem, AcessoAoJulgamentoDaBanca Acesso,
            DadosProtegidosDoJulgamento Protegidos) portas,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Guid bancaId = query.AtoAutorizado.Vinculos.BancaId;
        IReadOnlyList<JulgamentoDeRecurso> daBanca = await portas.Julgamentos
            .ListarEncaminhadosABancaAsync(query.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos = await portas.Montagem
            .ConferirImpedimentoAsync(bancaId, daBanca, agora, cancellationToken).ConfigureAwait(false);
        PaginaDeJulgamentos pagina = await portas.Julgamentos.ListarDaBancaAsync(query.ProcessoSeletivoId, bancaId,
            Filtro(query, daBanca, impedimentos, agora), query.Pagina, cancellationToken).ConfigureAwait(false);
        await portas.Acesso.RegistrarAsync(exercida, pagina.Itens, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<JulgamentoDeRecursoDaBancaDto> itens = await ItensAsync(
            query, (pagina, impedimentos), portas.Montagem, portas.Protegidos, agora, cancellationToken).ConfigureAwait(false);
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
        ListarJulgamentosDeRecursoDaBancaQuery query,
        (PaginaDeJulgamentos Pagina, IReadOnlyDictionary<Guid, ImpedimentoDaBanca> Impedimentos) lida,
        MontagemDaAtuacaoNoJulgamento montagem, DadosProtegidosDoJulgamento protegidos, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        (PaginaDeJulgamentos pagina, IReadOnlyDictionary<Guid, ImpedimentoDaBanca> impedimentos) = lida;
        IReadOnlyDictionary<Guid, QuemRecorreu> quem = await protegidos
            .LerQuemRecorreuAsync(query.ProcessoSeletivoId, pagina.Itens, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, DateTimeOffset> fins = await montagem
            .ListarFinsDoPrazoAsync(pagina.Itens, cancellationToken).ConfigureAwait(false);
        (IReadOnlySet<Guid> deUmaSoPessoa, Guid? designacaoId) = await UmaSoPessoaAsync(
            query, pagina, montagem, agora, cancellationToken).ConfigureAwait(false);
        return
        [
            .. pagina.Itens.Select(julgamento => ComAtribuicao(Item(julgamento, quem[julgamento.Id], fins[julgamento.Id], pagina.Instante,
                impedimentos.GetValueOrDefault(julgamento.Id) == ImpedimentoDaBanca.Nenhum
                    && deUmaSoPessoa.Contains(Encaminhamento(julgamento).VersaoRegenteId)), julgamento, designacaoId)),
        ];
    }

    // Em quais versões da página uma pessoa só decide e, havendo alguma, com que designação quem consulta atua.
    private static async Task<(IReadOnlySet<Guid> Versoes, Guid? DesignacaoId)> UmaSoPessoaAsync(
        ListarJulgamentosDeRecursoDaBancaQuery query, PaginaDeJulgamentos pagina, MontagemDaAtuacaoNoJulgamento montagem,
        DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Guid bancaId = query.AtoAutorizado.Vinculos.BancaId;
        IReadOnlySet<Guid> versoes = await montagem.ListarVersoesDeUmaSoPessoaAsync(query.ProcessoSeletivoId, bancaId,
            pagina.Itens.Select(static julgamento => Encaminhamento(julgamento).VersaoRegenteId), cancellationToken).ConfigureAwait(false);
        return versoes.Count == 0
            ? (versoes, null)
            : (versoes, await montagem.ObterDesignacaoDeQuemAtuaAsync(bancaId, agora, cancellationToken).ConfigureAwait(false));
    }

    private static JulgamentoDeRecursoDaBancaDto Item(JulgamentoDeRecurso julgamento, QuemRecorreu quem,
        DateTimeOffset fim, DateTimeOffset instante, bool umaSoPessoaDecide) => new(
            julgamento.Id,
            quem.NumeroInscricao,
            quem.Nome,
            quem.AnaliseContestada,
            ProjecaoDoRecurso.Decisao(julgamento.Contestada),
            Encaminhamento(julgamento).EncaminhadoEm,
            fim,
            CodigoComRotulo<SituacaoDoJulgamento>.De(julgamento.SituacaoEm(fim, instante)),
            umaSoPessoaDecide);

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
