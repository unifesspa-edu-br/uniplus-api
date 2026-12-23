namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Acha a confirmação do fim da importação das notas que ainda vale para uma etapa.</summary>
/// <remarks>Não autoriza e não trava: quem grava chama sob a trava do processo e a do cálculo da classificação.</remarks>
public sealed class LeituraDaConfirmacaoDaImportacaoDasNotas(
    IConfirmacoesDaImportacaoDasNotasRepository confirmacoes, ILeitorDosDadosAtuaisDaImportacaoDasNotas dados)
{
    /// <returns>A última confirmação da etapa, ou nulo quando não há nenhuma ou quando ela deixou de valer.</returns>
    internal async Task<ConfirmacaoDaImportacaoDasNotas?> ObterAQueValeAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, DateTimeOffset fimDasInscricoes, CancellationToken cancellationToken)
    {
        ConfirmacaoDaImportacaoDasNotas? ultima = await confirmacoes.ObterUltimaDaEtapaAsync(
            processoSeletivoId, etapaProcessoId, cancellationToken).ConfigureAwait(false);
        if (ultima is null) return null;
        DadosAtuaisDaImportacaoDasNotas atuais = await dados.LerAsync(
            processoSeletivoId, etapaProcessoId, fimDasInscricoes, cancellationToken).ConfigureAwait(false);
        return ValidadeDaConfirmacaoDasNotas.MotivoDeNaoValer(ultima, atuais) is null ? ultima : null;
    }
}
