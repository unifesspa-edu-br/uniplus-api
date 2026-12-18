namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaApuracao(IInscricaoRepository inscricoes)
{
    /// <returns>Os resumos das inscrições enviadas selecionadas, sem repetição e na ordem dos identificadores.</returns>
    internal async Task<Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>> SelecionarAsync(Guid processoId, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        if (ids is null) return Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>.Success(await ListarAsync(processoId, ct).ConfigureAwait(false));
        SelecaoDasInscricoes selecao = await SelecionarComRecusasAsync(processoId, [.. ids], ct).ConfigureAwait(false);
        return selecao.Recusas.Count > 0 ? Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>.ValidationFailure(selecao.Recusas)
            : Result<IReadOnlyList<ResumoDaInscricaoDoProcesso>>.Success(selecao.Resumos);
    }

    internal async Task<SelecaoDasInscricoes> SelecionarComRecusasAsync(Guid processoId, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(processoId, ids, new(false, false), ct).ConfigureAwait(false);
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> porId = resumos.DistinctBy(static resumo => resumo.Id).ToDictionary(static resumo => resumo.Id);
        List<FieldError> recusas = [];
        for (int i = 0; i < ids.Count; i++)
        {
            DomainError? recusa = Recusa(porId.GetValueOrDefault(ids[i]));
            if (recusa is not null) recusas.Add(new FieldError($"inscricaoIds[{i}]", recusa));
        }
        return new([.. porId.Values.Where(r => Recusa(r) is null).OrderBy(static r => r.Id)], recusas);
    }

    private static DomainError? Recusa(ResumoDaInscricaoDoProcesso? inscricao) => inscricao is null
        ? AcessoAInscricao.NaoEncontradaNoProcesso
        : inscricao.Situacao != SituacaoInscricao.Enviada
            ? new DomainError(InscricaoErrorCodes.NaoEnviada, "A inscrição não está enviada.") : null;

    private async Task<IReadOnlyList<ResumoDaInscricaoDoProcesso>> ListarAsync(Guid processoId, CancellationToken ct)
    {
        List<ResumoDaInscricaoDoProcesso> enviadas = [];
        (string SortKey, Guid Id)? proximo = null;
        do
        {
            (IReadOnlyList<ResumoDaInscricaoDoProcesso> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo) pagina =
                await inscricoes.ListarEnviadasDoProcessoAsync(processoId, proximo?.SortKey, proximo?.Id,
                100, PaginationDirection.Next, new(false, false), ct).ConfigureAwait(false);
            enviadas.AddRange(pagina.Itens.Where(static item => item.Situacao == SituacaoInscricao.Enviada));
            proximo = pagina.Proximo;
        }
        while (proximo is not null);
        return [.. enviadas.DistinctBy(static item => item.Id).OrderBy(static item => item.Id)];
    }
}

internal sealed record SelecaoDasInscricoes(IReadOnlyList<ResumoDaInscricaoDoProcesso> Resumos, IReadOnlyList<FieldError> Recusas);
