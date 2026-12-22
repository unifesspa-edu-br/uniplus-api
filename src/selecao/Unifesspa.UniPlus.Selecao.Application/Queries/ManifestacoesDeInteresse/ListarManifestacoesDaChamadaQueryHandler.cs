namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

/// <summary>
/// A lista das confirmações da chamada. Cada classe de dado se decide na unidade em que a consulta da fase foi
/// conferida, e não na dona do processo. A página só sai depois de registrado o acesso a cada inscrição.
/// </summary>
public sealed class ListarManifestacoesDaChamadaQueryHandler(
    ConferenciaDaChamadaConsultada chamadas,
    IManifestacoesDeInteresseRepository confirmacoes,
    AcessoAsManifestacoesDaChamada acesso,
    LinhasDasManifestacoesDaChamada linhas)
{
    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e o registro do acesso é publicado de forma síncrona no
    /// Kafka. A transação do Wolverine seguraria a conexão aberta até o broker confirmar.
    /// </summary>
    [NonTransactional]
    public async Task<Result<ManifestacoesDaChamada>> Handle(ListarManifestacoesDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<ChamadaConsultada> chamada = await chamadas
            .ConferirAsync(query.ProcessoSeletivoId, query.FaseId, query.NumeroDaChamada, cancellationToken).ConfigureAwait(false);
        return chamada.IsFailure
            ? Result<ManifestacoesDaChamada>.ValidationFailure(chamada.Errors)
            : Result<ManifestacoesDaChamada>.Success(await ListarAsync(query, chamada.Value!, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ManifestacoesDaChamada> ListarAsync(
        ListarManifestacoesDaChamadaQuery query, ChamadaConsultada chamada, CancellationToken cancellationToken)
    {
        ResourceContext inscricoes = AcessoAoProcesso.ResourceDaInscricao(chamada.UnidadeDaFaseId, query.ProcessoSeletivoId, inscricaoId: null);
        DecisoesDaProjecao decisoes = await acesso.DecidirAsync(inscricoes, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await confirmacoes.ListarDaChamadaAsync(query.ProcessoSeletivoId, chamada.Numero, query.AfterSortKey, query.AfterId, query.Limit,
                query.Direction, cancellationToken).ConfigureAwait(false);
        await acesso.RegistrarAsync(decisoes, inscricoes, pagina, cancellationToken).ConfigureAwait(false);

        return new(await linhas.MontarAsync(query.ProcessoSeletivoId, pagina, decisoes, cancellationToken).ConfigureAwait(false), anterior, proximo);
    }
}
