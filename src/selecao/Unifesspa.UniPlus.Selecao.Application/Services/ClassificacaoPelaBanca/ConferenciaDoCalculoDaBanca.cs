namespace Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Lugar">A fase ou a etapa do item do cálculo; nulo quando o cálculo não é de um resultado da fase da banca.</param>
internal sealed record CalculoConferidoPelaBanca(CalculoDaClassificacao? Calculo, LugarDaDecisao? Lugar, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere se o cálculo sobre o qual a banca quer agir é de um resultado da fase dela e se é o que vale agora.</summary>
internal sealed class ConferenciaDoCalculoDaBanca(
    ILeitorDoCalculoDasInscricoes calculos, ILeitorDoUltimoCalculoDaClassificacao ultimos, LeituraDaOcorrenciaDoItem ocorrencias)
{
    internal static FieldError InformadoInvalido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, "O cálculo informado não é de um resultado desta fase."));

    internal static FieldError Substituido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoSubstituido, "Há um cálculo mais recente, ou o edital ou a forma de calcular mudou depois dele. Atualize a consulta."));

    internal static FieldError Recusa(DomainError erro) => new("calculoId", erro);

    /// <summary>Sem cálculo informado não há recusa aqui: ela sai com as do que foi declarado no pedido.</summary>
    /// <param name="inscricaoIds">As inscrições cujas participações o cálculo traz.</param>
    internal async Task<CalculoConferidoPelaBanca> ConferirAsync(Guid calculoId, AtoAutorizadoDaBanca ato, Guid processoId,
        ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        if (calculoId == Guid.Empty)
            return new(null, null, []);
        CalculoDaClassificacao? calculo = await calculos.LerAsync(processoId, calculoId, inscricaoIds, ct).ConfigureAwait(false);
        if (calculo is null
            || LugaresDaClassificacaoNaFase.DoItem(calculo.ItemDoEdital, ato.TipoFaseOrigemId, versao.Configuracao) is not { } lugar)
            return new(null, null, [InformadoInvalido]);
        return new(calculo, lugar, await EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false) ? [] : [Substituido]);
    }

    /// <summary>
    /// Depois da publicação, os pareceres que ela conferiu não mudam (ADR-0196), e não se aponta erro no resultado. A falha da leitura também é
    /// recusa. Não depende de o cálculo ser o que vale agora.
    /// </summary>
    /// <param name="jaPublicado">O erro com que o ato diz que o resultado já foi publicado.</param>
    /// <returns>Vazia quando o resultado do item do cálculo ainda não foi publicado no ciclo vigente.</returns>
    internal async Task<IReadOnlyList<FieldError>> RecusasDaPublicacaoAsync(
        CalculoDaClassificacao calculo, ConfiguracaoVigente versao, DomainError jaPublicado, CancellationToken ct)
    {
        Result<bool> publicado = await ocorrencias.JaPublicadoAsync(
            calculo.ProcessoSeletivoId, calculo.ItemDoEdital, versao, ct).ConfigureAwait(false);
        if (publicado.IsFailure)
            return [new(null, publicado.Error!)];
        return publicado.Value ? [new(null, jaPublicado)] : [];
    }

    /// <summary>
    /// Por que o cálculo de um resultado da fase não aceita agora nenhum ato da banca; nulo quando aceita. O resultado publicado vem primeiro,
    /// porque um cálculo novo não o faria aceitar. Não confere se os dados das inscrições mudaram.
    /// </summary>
    /// <param name="publicado">Se o resultado do item já foi publicado.</param>
    /// <param name="jaPublicado">O erro com que o ato diz que o resultado já foi publicado.</param>
    internal async Task<DomainError?> RecusaAsync(
        CalculoDaClassificacao calculo, ConfiguracaoVigente versao, bool publicado, DomainError jaPublicado, CancellationToken ct)
    {
        if (publicado)
            return jaPublicado;
        return await EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false) ? null : Substituido.Error;
    }

    /// <summary>Se o cálculo é o mais recente do resultado dele, mesmo que o edital tenha mudado depois.</summary>
    internal async Task<bool> EhOMaisRecenteAsync(CalculoDaClassificacao calculo, CancellationToken ct) =>
        (await UltimoAsync(calculo, ct).ConfigureAwait(false))?.Id == calculo.Id;

    /// <summary>Se é o mais recente e nem o edital nem a forma de calcular mudou depois. Não confere se os dados das inscrições mudaram.</summary>
    internal async Task<bool> EhOQueValeAgoraAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        UltimoCalculoDaClassificacao? ultimo = await UltimoAsync(calculo, ct).ConfigureAwait(false);
        return ultimo?.Id == calculo.Id && ComparacaoDoCalculoComOsDadosAtuais.DaVersao(ultimo, versao) is null;
    }

    private Task<UltimoCalculoDaClassificacao?> UltimoAsync(CalculoDaClassificacao calculo, CancellationToken ct) => ultimos.LerAsync(calculo.OcorrenciaDoItem(), ct);
}
