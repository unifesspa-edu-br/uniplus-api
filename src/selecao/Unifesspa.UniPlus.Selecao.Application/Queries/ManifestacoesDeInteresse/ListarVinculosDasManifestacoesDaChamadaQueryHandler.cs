namespace Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

/// <summary>Consulta os vínculos depois de registrar o acesso às inscrições.</summary>
public sealed class ListarVinculosDasManifestacoesDaChamadaQueryHandler(
    ConferenciaDaChamadaConsultada chamadas, IPrazosDaManifestacaoDeInteresseRepository prazos,
    IManifestacoesDeInteresseRepository confirmacoes, AcessoAsManifestacoesDaChamada acesso,
    IFaseNaVersaoVigente fases, IConsultaDoVinculoDasInscricoes vinculos, TimeProvider relogio)
{
    private static readonly PermissaoSelecao[] Permissoes = [PermissaoSelecao.ManifestacoesDeInteresseConsultar];

    [NonTransactional]
    public async Task<Result<VinculosDasManifestacoesDaChamada>> Handle(
        ListarVinculosDasManifestacoesDaChamadaQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<ChamadaConsultada> chamada = await chamadas.ConferirAsync(query.ProcessoSeletivoId, query.FaseId,
            query.NumeroDaChamada, Permissoes, cancellationToken).ConfigureAwait(false);
        return chamada.IsFailure
            ? Result<VinculosDasManifestacoesDaChamada>.ValidationFailure(chamada.Errors)
            : await ListarDaFaseAsync(query, chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VinculosDasManifestacoesDaChamada>> ListarDaFaseAsync(
        ListarVinculosDasManifestacoesDaChamadaQuery query, ChamadaConsultada chamada, CancellationToken cancellationToken)
    {
        PrazoDaManifestacaoDeInteresse? prazo = await prazos.ObterVigenteAsync(query.ProcessoSeletivoId, chamada.Numero, cancellationToken)
            .ConfigureAwait(false);
        return prazo?.FaseChave == chamada.FaseChave
            ? await ListarAsync(query, chamada, cancellationToken).ConfigureAwait(false)
            : Result<VinculosDasManifestacoesDaChamada>.Success(new([], null, null));
    }

    private async Task<Result<VinculosDasManifestacoesDaChamada>> ListarAsync(
        ListarVinculosDasManifestacoesDaChamadaQuery query, ChamadaConsultada chamada, CancellationToken cancellationToken)
    {
        ResourceContext inscricoes = AcessoAoProcesso.ResourceDaInscricao(chamada.UnidadeDaFaseId, query.ProcessoSeletivoId, inscricaoId: null);
        DecisoesDaProjecao decisoes = await acesso.DecidirAsync<VinculoDaManifestacaoDto>(inscricoes, cancellationToken).ConfigureAwait(false);
        (IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await confirmacoes.ListarDaChamadaAsync(query.ProcessoSeletivoId, chamada.Numero, query.AfterSortKey, query.AfterId,
                query.Limit, query.Direction, cancellationToken).ConfigureAwait(false);
        Result registrado = await acesso.RegistrarAsync<VinculoDaManifestacaoDto>(decisoes, inscricoes, pagina, cancellationToken).ConfigureAwait(false);
        return registrado.IsFailure
            ? Result<VinculosDasManifestacoesDaChamada>.Failure(registrado.Error!)
            : await MontarAsync(query, pagina, decisoes, anterior, proximo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VinculosDasManifestacoesDaChamada>> MontarAsync(ListarVinculosDasManifestacoesDaChamadaQuery query,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, DecisoesDaProjecao decisoes,
        (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo, CancellationToken cancellationToken)
    {
        if (pagina.Count == 0 || !decisoes.PermitePropriedade<VinculoDaManifestacaoDto>(nameof(VinculoDaManifestacaoDto.VinculoAtivo)))
        {
            return Result<VinculosDasManifestacoesDaChamada>.Success(new([.. pagina.Select(static m => new VinculoDaManifestacaoDto(m.Id, null))], anterior, proximo));
        }

        Result<FaseNaVersaoVigente> fase = await fases.LerAsync(query.ProcessoSeletivoId, query.FaseId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
        return fase.IsFailure
            ? Result<VinculosDasManifestacoesDaChamada>.ValidationFailure(fase.Errors)
            : Result<VinculosDasManifestacoesDaChamada>.Success(new(await ConsultarAsync(query, pagina, fase.Value!, cancellationToken)
                .ConfigureAwait(false), anterior, proximo));
    }

    private async Task<IReadOnlyList<VinculoDaManifestacaoDto>> ConsultarAsync(ListarVinculosDasManifestacoesDaChamadaQuery query,
        IReadOnlyList<ManifestacaoDeInteresseRecebida> pagina, FaseNaVersaoVigente fase, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. pagina.Select(static m => m.InscricaoId).Distinct()];
        IReadOnlyDictionary<Guid, SituacaoDoVinculoAtivo> situacoes = fase.AlgumDocumentoDependeDoVinculo
            ? await vinculos.ConsultarAsync(query.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false)
            : ids.ToDictionary(static id => id, static _ => SituacaoDoVinculoAtivo.NaoSeAplica);
        return [.. pagina.Select(m => new VinculoDaManifestacaoDto(m.Id, CodigoComRotulo<SituacaoDoVinculoAtivo>.De(situacoes[m.InscricaoId])))];
    }
}
