namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Wolverine.Attributes;

public static class ListarInscricoesAindaSemLinhaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ListarInscricoesAindaSemLinhaResult>> Handle(
        ListarInscricoesAindaSemLinhaQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        IInscricoesAindaSemLinhaDoEnemReader reader, IInscricaoRepository inscricoes,
        IProcessoSeletivoRepository processos, ProjetorDaListagemDeInscricoes projetor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(inscricoes);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(projetor);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.AtoAutorizado.VersaoConfiguracaoId,
            exigeNotaDoEnem: false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<ListarInscricoesAindaSemLinhaResult>.Failure(escopo.Error!);
        }
        return await PaginaDoProcessoAsync(query, reader, inscricoes, processos, projetor, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> PaginaDoProcessoAsync(
        ListarInscricoesAindaSemLinhaQuery query, IInscricoesAindaSemLinhaDoEnemReader reader, IInscricaoRepository inscricoes,
        IProcessoSeletivoRepository processos, ProjetorDaListagemDeInscricoes projetor, CancellationToken cancellationToken)
    {
        UnidadeENomeDoProcesso? processo = await processos.ObterUnidadeENomeAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (processo is null)
        {
            return Result<ListarInscricoesAindaSemLinhaResult>.Success(new([], null, null, null));
        }
        return await PaginaProjetadaAsync(query, processo, reader, inscricoes, projetor, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> PaginaProjetadaAsync(
        ListarInscricoesAindaSemLinhaQuery query, UnidadeENomeDoProcesso processo, IInscricoesAindaSemLinhaDoEnemReader reader,
        IInscricaoRepository inscricoes, ProjetorDaListagemDeInscricoes projetor, CancellationToken cancellationToken)
    {
        ResourceContext resource = query.AtoAutorizado.Recurso(
            query.ProcessoSeletivoId, PermissaoSelecao.LotesDoRetornoDoInepConsultar.Requisito.Sensibilidade).Value!;
        Result<ProjecaoDaListagemDeInscricoes> projecao = await projetor.DecidirAsync(query.ProcessoSeletivoId, resource,
            PermissaoSelecao.LotesDoRetornoDoInepConsultar.Requisito, cancellationToken).ConfigureAwait(false);
        return projecao.IsFailure ? Result<ListarInscricoesAindaSemLinhaResult>.Failure(projecao.Error!)
            : await PaginaRegistradaAsync(query, processo, projecao.Value!, reader, inscricoes, projetor, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> PaginaRegistradaAsync(
        ListarInscricoesAindaSemLinhaQuery query, UnidadeENomeDoProcesso processo, ProjecaoDaListagemDeInscricoes projecao,
        IInscricoesAindaSemLinhaDoEnemReader reader, IInscricaoRepository inscricoes, ProjetorDaListagemDeInscricoes projetor,
        CancellationToken cancellationToken)
    {
        PaginaDeInscricoesAindaSemLinha pagina = await reader.ListarAsync(new PedidoDeInscricoesAindaSemLinha(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.AfterSortKey, query.AfterId,
            query.Limit, query.Direction, query.IncluirTotal), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            query.ProcessoSeletivoId, pagina.InscricaoIds, projecao.DadosPessoaisLidos, cancellationToken).ConfigureAwait(false);
        await projetor.RegistrarCadaInscricaoAsync(projecao, resumos, cancellationToken).ConfigureAwait(false);
        return MontarResultado(query, processo, pagina, resumos, projecao);
    }

    private static Result<ListarInscricoesAindaSemLinhaResult> MontarResultado(
        ListarInscricoesAindaSemLinhaQuery query, UnidadeENomeDoProcesso processo, PaginaDeInscricoesAindaSemLinha pagina,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos, ProjecaoDaListagemDeInscricoes projecao)
    {
        ProcessoDaInscricaoDto processoDaInscricao = new(query.ProcessoSeletivoId, processo.Nome);
        InscricaoDoProcessoDto[] itens = [.. resumos.Select(resumo => projecao.Projetar(resumo, processoDaInscricao))];
        return Result<ListarInscricoesAindaSemLinhaResult>.Success(new ListarInscricoesAindaSemLinhaResult(
            itens, pagina.Anterior, pagina.Proximo, pagina.Total));
    }
}
