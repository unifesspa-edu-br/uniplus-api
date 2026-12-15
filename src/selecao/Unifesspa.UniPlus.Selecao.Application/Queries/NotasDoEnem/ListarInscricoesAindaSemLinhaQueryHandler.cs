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
        return await ResolverAsync(query, escopos, reader, inscricoes, processos, projetor, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> ResolverAsync(
        ListarInscricoesAindaSemLinhaQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        IInscricoesAindaSemLinhaDoEnemReader reader, IInscricaoRepository inscricoes,
        IProcessoSeletivoRepository processos, ProjetorDaListagemDeInscricoes projetor, CancellationToken cancellationToken)
    {
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, exigeNotaDoEnem: false,
            cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<ListarInscricoesAindaSemLinhaResult>.Failure(escopo.Error!);
        }
        UnidadeENomeDoProcesso? processo = await processos.ObterUnidadeENomeAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (processo is null)
        {
            return Result<ListarInscricoesAindaSemLinhaResult>.Success(new([], null, null, null));
        }
        return await ConsultarAsync(query, processo, reader, inscricoes, projetor, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> ConsultarAsync(
        ListarInscricoesAindaSemLinhaQuery query, UnidadeENomeDoProcesso processo, IInscricoesAindaSemLinhaDoEnemReader reader,
        IInscricaoRepository inscricoes, ProjetorDaListagemDeInscricoes projetor, CancellationToken cancellationToken)
    {
        ResourceContext resource = AcessoAoProcesso.ResourceDaInscricao(processo.UnidadeId, query.ProcessoSeletivoId, inscricaoId: null);
        ProjecaoDaListagemDeInscricoes projecao = await projetor.DecidirAsync(query.ProcessoSeletivoId, resource, cancellationToken).ConfigureAwait(false);
        PaginaDeInscricoesAindaSemLinha pagina = await reader.ListarAsync(new PedidoDeInscricoesAindaSemLinha(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.DepoisDoId,
            query.Limite, query.Direcao, query.IncluirTotal), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            query.ProcessoSeletivoId, pagina.InscricaoIds, projecao.DadosPessoaisLidos, cancellationToken).ConfigureAwait(false);
        if (resumos.Count > 0)
        {
            await projetor.RegistrarCadaInscricaoAsync(projecao, resource, resumos, cancellationToken, PermissaoSelecao.NotasEnemImportar.Requisito).ConfigureAwait(false);
        }
        return MontarResultado(query, processo, pagina, resumos, projecao);
    }

    private static Result<ListarInscricoesAindaSemLinhaResult> MontarResultado(
        ListarInscricoesAindaSemLinhaQuery query, UnidadeENomeDoProcesso processo, PaginaDeInscricoesAindaSemLinha pagina,
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos, ProjecaoDaListagemDeInscricoes projecao)
    {
        ProcessoDaInscricaoDto processoDaInscricao = new(query.ProcessoSeletivoId, processo.Nome);
        InscricaoDoProcessoDto[] itens = [.. resumos.Select(resumo => projecao.Projetar(resumo, processoDaInscricao))];
        return Result<ListarInscricoesAindaSemLinhaResult>.Success(new ListarInscricoesAindaSemLinhaResult(
            itens, pagina.HaAnterior && pagina.InscricaoIds.Count > 0 ? ("id", pagina.InscricaoIds[0]) : null,
            pagina.HaProxima && pagina.InscricaoIds.Count > 0 ? ("id", pagina.InscricaoIds[^1]) : null, pagina.Total));
    }

}
