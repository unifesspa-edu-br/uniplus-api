namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o que escolhe a configuração em que uma inscrição é avaliada, sem dado pessoal.</summary>
internal static class LeituraDaInscricaoEnviada
{
    /// <returns>Vazia quando a inscrição não está enviada.</returns>
    internal static async Task<IReadOnlyList<InscricaoNaVersaoFixada>> LerEnviadaNaVersaoFixadaAsync(
        this IInscricaoRepository inscricoes, Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes
            .ObterResumosAsync(processoSeletivoId, [inscricaoId], new(false, false), cancellationToken).ConfigureAwait(false);
        return [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada).Select(InscricaoNaVersaoFixada.De)];
    }
}
