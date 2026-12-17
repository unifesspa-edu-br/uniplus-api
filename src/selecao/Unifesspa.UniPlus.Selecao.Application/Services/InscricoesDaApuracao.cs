namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InscricoesDaApuracao(IInscricaoRepository inscricoes)
{
    internal async Task<Result<IReadOnlyList<Guid>>> SelecionarAsync(Guid processoId, IReadOnlyCollection<Guid>? ids, CancellationToken ct)
    {
        if (ids is null) return Result<IReadOnlyList<Guid>>.Success(await ListarAsync(processoId, ct).ConfigureAwait(false));
        Guid[] pedidos = [.. ids];
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(processoId, pedidos, new(false, false), ct).ConfigureAwait(false);
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> porId = resumos.DistinctBy(static resumo => resumo.Id).ToDictionary(static resumo => resumo.Id);
        List<FieldError> recusas = [];
        for (int i = 0; i < pedidos.Length; i++)
        {
            DomainError? recusa = Recusa(porId.GetValueOrDefault(pedidos[i]));
            if (recusa is not null) recusas.Add(new FieldError($"inscricaoIds[{i}]", recusa));
        }
        return recusas.Count > 0 ? Result<IReadOnlyList<Guid>>.ValidationFailure(recusas)
            : Result<IReadOnlyList<Guid>>.Success([.. pedidos.Distinct().Order()]);
    }

    private static DomainError? Recusa(ResumoDaInscricaoDoProcesso? inscricao) => inscricao is null
        ? AcessoAInscricao.NaoEncontradaNoProcesso
        : inscricao.Situacao != SituacaoInscricao.Enviada
            ? new DomainError(InscricaoErrorCodes.NaoEnviada, "A inscrição não está enviada.") : null;

    private async Task<IReadOnlyList<Guid>> ListarAsync(Guid processoId, CancellationToken ct)
    {
        List<Guid> ids = [];
        (string SortKey, Guid Id)? proximo = null;
        do
        {
            (IReadOnlyList<ResumoDaInscricaoDoProcesso> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo) pagina =
                await inscricoes.ListarEnviadasDoProcessoAsync(processoId, proximo?.SortKey, proximo?.Id,
                100, PaginationDirection.Next, new(false, false), ct).ConfigureAwait(false);
            ids.AddRange(pagina.Itens.Where(static item => item.Situacao == SituacaoInscricao.Enviada).Select(static item => item.Id));
            proximo = pagina.Proximo;
        }
        while (proximo is not null);
        return [.. ids.Order()];
    }
}
