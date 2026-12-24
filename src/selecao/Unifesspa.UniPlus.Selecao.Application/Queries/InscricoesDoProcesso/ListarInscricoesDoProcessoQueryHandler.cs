namespace Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Wolverine.Attributes;

/// <summary>
/// A listagem de quem opera o processo, projetada pela permissão da classe de cada campo (ADR-0153). A decisão é uma
/// só, sobre o processo, tomada antes de ler a página, e dela saem os registros: um por inscrição exibida, gravados numa
/// só mensagem. A página só sai depois da decisão permitida e do registro gravado.
/// </summary>
public static class ListarInscricoesDoProcessoQueryHandler
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e o registro do acesso é publicado de forma síncrona no
    /// Kafka. A transação ambiente do Wolverine seguraria a conexão aberta até o broker confirmar.
    /// </summary>
    [NonTransactional]
    public static async Task<Result<ListarInscricoesDoProcessoResult>> Handle(
        ListarInscricoesDoProcessoQuery query, ProjetorDaListagemDeInscricoes projetor,
        IProcessoSeletivoRepository processoRepository, IInscricaoRepository inscricaoRepository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(projetor);
        ArgumentNullException.ThrowIfNull(processoRepository);
        ArgumentNullException.ThrowIfNull(inscricaoRepository);
        UnidadeENomeDoProcesso? processo = await processoRepository.ObterUnidadeENomeAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return processo is null ? Result<ListarInscricoesDoProcessoResult>.Success(new([], null, null))
            : await PaginaDecididaAsync(query, processo, projetor, inscricaoRepository, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesDoProcessoResult>> PaginaDecididaAsync(
        ListarInscricoesDoProcessoQuery query, UnidadeENomeDoProcesso processo, ProjetorDaListagemDeInscricoes projetor,
        IInscricaoRepository inscricoesRepository, CancellationToken cancellationToken)
    {
        ResourceContext resource = AcessoAoProcesso.ResourceDaInscricao(processo.UnidadeId, query.ProcessoSeletivoId, inscricaoId: null);
        Result<ProjecaoDaListagemDeInscricoes> projecao = await projetor.DecidirAsync(
            query.ProcessoSeletivoId, resource, PermissaoSelecao.InscricoesConsultar.Requisito, cancellationToken).ConfigureAwait(false);
        return projecao.IsFailure ? Result<ListarInscricoesDoProcessoResult>.Failure(projecao.Error!)
            : Result<ListarInscricoesDoProcessoResult>.Success(
                await PaginaRegistradaAsync(query, processo, projecao.Value!, projetor, inscricoesRepository, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<ListarInscricoesDoProcessoResult> PaginaRegistradaAsync(
        ListarInscricoesDoProcessoQuery query, UnidadeENomeDoProcesso processo, ProjecaoDaListagemDeInscricoes projecao,
        ProjetorDaListagemDeInscricoes projetor, IInscricaoRepository inscricoesRepository, CancellationToken cancellationToken)
    {
        (IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) = await inscricoesRepository
            .ListarEnviadasDoProcessoAsync(query.ProcessoSeletivoId, query.AfterSortKey, query.AfterId, query.Limit, query.Direction,
                projecao.DadosPessoaisLidos, cancellationToken).ConfigureAwait(false);
        await projetor.RegistrarCadaInscricaoAsync(projecao, inscricoes, cancellationToken).ConfigureAwait(false);
        ProcessoDaInscricaoDto daListagem = new(query.ProcessoSeletivoId, processo.Nome);
        return new([.. inscricoes.Select(i => projecao.Projetar(i, daListagem))], anterior, proximo);
    }
}
