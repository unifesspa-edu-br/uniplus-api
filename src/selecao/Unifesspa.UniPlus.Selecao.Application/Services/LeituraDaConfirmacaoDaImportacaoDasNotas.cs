namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A etapa cuja importação das notas se confirma e o fim das inscrições do processo.</summary>
internal sealed record ExigenciaDaConfirmacao(Guid EtapaProcessoId, DateTimeOffset FimDasInscricoes);

/// <summary>A última confirmação de uma etapa e por que ela não vale.</summary>
/// <param name="MotivoDeNaoValer">Nulo quando ela vale.</param>
internal sealed record UltimaConfirmacaoLida(ConfirmacaoDaImportacaoDasNotas Confirmacao, MotivoDaConfirmacaoSemValor? MotivoDeNaoValer);

/// <summary>Acha a confirmação do fim da importação das notas de uma etapa e diz se ela ainda vale.</summary>
/// <remarks>Não autoriza e não trava: quem grava chama sob a trava do processo e a do cálculo da classificação.</remarks>
public sealed class LeituraDaConfirmacaoDaImportacaoDasNotas(
    IConfirmacoesDaImportacaoDasNotasRepository confirmacoes, ILeitorDosDadosAtuaisDaImportacaoDasNotas dados)
{
    /// <returns>Nulo quando não há confirmação a procurar.</returns>
    // Só há confirmação a procurar em processo com nota do ENEM e que recebe inscrição pelo sistema.
    internal static ExigenciaDaConfirmacao? ExigidaEm(ConfiguracaoVigente vigente) =>
        RegrasDoCalculoDaClassificacao.EtapaDoEnem(vigente.Configuracao.Avaliacao) is { } etapa
            && JanelaDaInscricao.Da(vigente.Configuracao, vigente.Dados) is { IsSuccess: true, Value: { } periodo }
            ? new(etapa.Id, periodo.Fim)
            : null;

    /// <returns>A última confirmação da etapa, ou nulo quando não há nenhuma ou quando ela deixou de valer.</returns>
    internal async Task<ConfirmacaoDaImportacaoDasNotas?> ObterAQueValeAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, DateTimeOffset fimDasInscricoes, CancellationToken cancellationToken) =>
        await ObterUltimaAsync(processoSeletivoId, etapaProcessoId, fimDasInscricoes, cancellationToken).ConfigureAwait(false)
            is { MotivoDeNaoValer: null } lida
            ? lida.Confirmacao
            : null;

    /// <returns>A última confirmação da etapa, valendo ou não; nulo quando nunca houve.</returns>
    internal async Task<UltimaConfirmacaoLida?> ObterUltimaAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, DateTimeOffset fimDasInscricoes, CancellationToken cancellationToken)
    {
        ConfirmacaoDaImportacaoDasNotas? ultima = await confirmacoes.ObterUltimaDaEtapaAsync(
            processoSeletivoId, etapaProcessoId, cancellationToken).ConfigureAwait(false);
        if (ultima is null) return null;
        DadosAtuaisDaImportacaoDasNotas atuais = await dados.LerAsync(
            processoSeletivoId, etapaProcessoId, fimDasInscricoes, cancellationToken).ConfigureAwait(false);
        return new(ultima, ValidadeDaConfirmacaoDasNotas.MotivoDeNaoValer(ultima, atuais));
    }
}
