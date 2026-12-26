namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Registra um acesso por inscrição mostrada na agenda e lê o nome de exibição das pessoas. As rotas que as listam só deixam passar quem
/// está designado à banca ou indica a banca das pessoas convocadas.
/// </summary>
/// <remarks>Sem o registro gravado, nenhum nome é decifrado (ADR-0153).</remarks>
public sealed class NomesNaAgenda(AcessoAsInscricoesExibidas exibidas, IIdentificacaoDasInscricoes identificacao)
{
    /// <returns>O nome por inscrição; vazio quando não há inscrição a mostrar.</returns>
    internal async Task<IReadOnlyDictionary<Guid, string>> RegistrarELerAsync(
        AcessoAAgendaDasBancas acesso, Guid processoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        if (inscricaoIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        await exibidas.RegistrarAsync(acesso.DecisaoDaLeitura, inscricaoIds, cancellationToken).ConfigureAwait(false);
        return await identificacao.LerNomesAsync(processoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
    }
}
