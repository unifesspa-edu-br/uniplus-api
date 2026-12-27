namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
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
    IPrazosDaManifestacaoDeInteresseRepository prazos,
    IManifestacoesDeInteresseRepository confirmacoes,
    AcessoAsManifestacoesDaChamada acesso,
    LinhasDasManifestacoesDaChamada linhas)
{
    // A lista de quem confirmou só se abre a quem consulta: definir o prazo não basta.
    private static readonly PermissaoSelecao[] PermissoesQueConsultam = [PermissaoSelecao.ManifestacoesDeInteresseConsultar];

    /// <summary>
    /// <c>[NonTransactional]</c>: a consulta não grava no banco, e o registro do acesso é publicado de forma síncrona no
    /// Kafka. A transação do Wolverine seguraria a conexão aberta até o broker confirmar.
    /// </summary>
    [NonTransactional]
    public async Task<Result<ManifestacoesDaChamada>> Handle(ListarManifestacoesDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<ChamadaConsultada> chamada = await chamadas
            .ConferirAsync(query.ProcessoSeletivoId, query.FaseId, query.NumeroDaChamada, PermissoesQueConsultam, cancellationToken)
            .ConfigureAwait(false);
        return chamada.IsFailure
            ? Result<ManifestacoesDaChamada>.ValidationFailure(chamada.Errors)
            : await ListarDaFaseAsync(query, chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    // As confirmações são da fase gravada no prazo: pedida por outra fase, a chamada não tem confirmação a mostrar.
    private async Task<Result<ManifestacoesDaChamada>> ListarDaFaseAsync(
        ListarManifestacoesDaChamadaQuery query, ChamadaConsultada chamada, CancellationToken cancellationToken)
    {
        PrazoDaManifestacaoDeInteresse? prazo = await prazos
            .ObterVigenteAsync(query.ProcessoSeletivoId, chamada.Numero, cancellationToken).ConfigureAwait(false);
        return prazo?.FaseChave == chamada.FaseChave
            ? await ListarAsync(query, chamada, cancellationToken).ConfigureAwait(false)
            : Result<ManifestacoesDaChamada>.Success(new([], null, null));
    }

    private async Task<Result<ManifestacoesDaChamada>> ListarAsync(
        ListarManifestacoesDaChamadaQuery query, ChamadaConsultada chamada, CancellationToken cancellationToken)
    {
        ResourceContext inscricoes = AcessoAoProcesso.ResourceDaInscricao(chamada.UnidadeDaFaseId, query.ProcessoSeletivoId, inscricaoId: null);
        DecisoesDaProjecao decisoes = await acesso.DecidirAsync<ManifestacaoDaChamadaDto>(inscricoes, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await confirmacoes.ListarDaChamadaAsync(query.ProcessoSeletivoId, chamada.Numero, query.AfterSortKey, query.AfterId, query.Limit,
                query.Direction, cancellationToken).ConfigureAwait(false);
        Result registrado = await acesso.RegistrarAsync<ManifestacaoDaChamadaDto>(decisoes, inscricoes, pagina, cancellationToken).ConfigureAwait(false);

        return registrado.IsFailure
            ? Result<ManifestacoesDaChamada>.Failure(registrado.Error!)
            : Result<ManifestacoesDaChamada>.Success(new(await linhas
                .MontarAsync(query.ProcessoSeletivoId, pagina, decisoes, cancellationToken).ConfigureAwait(false), anterior, proximo));
    }
}
