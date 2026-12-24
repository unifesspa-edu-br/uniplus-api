namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Lugar">A fase ou a etapa do item do cálculo; nulo quando o cálculo não é de um resultado da fase da banca.</param>
internal sealed record CalculoConferido(CalculoDaClassificacao? Calculo, LugarDaDecisao? Lugar, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere se o cálculo informado é de um resultado da fase da banca, se é o que vale agora e se chegou ao fim. O registro do parecer e a
/// consulta da banca perguntam aqui se um cálculo aceita parecer.
/// </summary>
internal sealed class ConferenciaDoCalculoDoParecer(ILeitorDoCalculoDasInscricoes calculos, ILeitorDoUltimoCalculoDaClassificacao ultimos)
{
    internal static FieldError InformadoInvalido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, "O cálculo informado não é de um resultado desta fase."));

    internal static FieldError Substituido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoSubstituido, "Há um cálculo mais recente, ou o edital ou a forma de calcular mudou depois dele. Atualize a consulta."));

    internal async Task<CalculoConferido> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        // Sem cálculo informado, a recusa já saiu com as do que foi declarado no pedido.
        if (command.CalculoId == Guid.Empty)
            return new(null, null, []);
        CalculoDaClassificacao? calculo = await calculos.LerAsync(command.ProcessoSeletivoId, command.CalculoId, inscricaoIds, ct).ConfigureAwait(false);
        if (calculo is null || LugarNaFase(calculo.ItemDoEdital, command.AtoAutorizado.TipoFaseOrigemId, versao.Configuracao) is not { } lugar)
            return new(null, null, [InformadoInvalido]);
        return new(calculo, lugar, await RecusaAsync(calculo, versao, ct).ConfigureAwait(false) is { } recusa ? [recusa] : []);
    }

    /// <summary>Por que o cálculo de um resultado da fase não aceita parecer agora; nulo quando aceita. Não confere se os dados das inscrições mudaram.</summary>
    /// <param name="calculo">O cálculo, com as ofertas e as vagas; as inscrições não são lidas aqui.</param>
    internal async Task<FieldError?> RecusaAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        if (!await EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false))
            return Substituido;
        return calculo.RecusaPorNaoTerChegadoAoFim() is { } recusa ? Recusa(recusa) : null;
    }

    /// <summary>Se o cálculo é o mais recente do resultado dele, mesmo que o edital tenha mudado depois.</summary>
    internal async Task<bool> EhOMaisRecenteAsync(CalculoDaClassificacao calculo, CancellationToken ct) =>
        (await UltimoAsync(calculo, ct).ConfigureAwait(false))?.Id == calculo.Id;

    private Task<UltimoCalculoDaClassificacao?> UltimoAsync(CalculoDaClassificacao calculo, CancellationToken ct) => ultimos.LerAsync(
        OcorrenciaDoItemDoEdital.Criar(calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem), ct);

    private async Task<bool> EhOQueValeAgoraAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        UltimoCalculoDaClassificacao? ultimo = await UltimoAsync(calculo, ct).ConfigureAwait(false);
        return ultimo?.Id == calculo.Id && ComparacaoDoCalculoComOsDadosAtuais.DaVersao(ultimo, versao) is null;
    }

    /// <summary>A fase e as etapas dela em que a classificação é decidida, a fase primeiro.</summary>
    internal static IReadOnlyList<LugarDaDecisao> LugaresNaFase(Guid tipoFaseOrigemId, ConfiguracaoPublicada configuracao)
    {
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyCollection<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        LugaresDaDecisao declarados = LugaresDaDecisao.Das(fases, etapas);
        return
        [
            .. etapas.Select(static etapa => LugarDaDecisao.DaEtapa(etapa.Id)).Prepend(LugarDaDecisao.DaFase(tipoFaseOrigemId))
                .Where(lugar => declarados.Declara(lugar, TipoMotivoDeDecisao.Classificacao)
                    && FaseDoLugar(lugar, fases, etapas) == tipoFaseOrigemId),
        ];
    }

    /// <summary>A fase ou a etapa que publica o item, quando ela decide a classificação e é da fase informada; senão, nulo.</summary>
    internal static LugarDaDecisao? LugarNaFase(string itemDoEdital, Guid tipoFaseOrigemId, ConfiguracaoPublicada configuracao)
    {
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyCollection<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        return LugarDaDecisao.DoItemDoEdital(itemDoEdital) is { } lugar
            && LugaresDaDecisao.Das(fases, etapas).Declara(lugar, TipoMotivoDeDecisao.Classificacao)
            && FaseDoLugar(lugar, fases, etapas) == tipoFaseOrigemId
                ? lugar
                : null;
    }

    private static Guid? FaseDoLugar(LugarDaDecisao lugar, IReadOnlyCollection<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas)
    {
        if (lugar.EtapaProcessoId is not { } etapaId)
            return lugar.TipoFaseOrigemId;
        string? codigoDaFase = etapas.FirstOrDefault(etapa => etapa.Id == etapaId)?.FaseCodigo;
        return fases.FirstOrDefault(fase => string.Equals(fase.Codigo, codigoDaFase, StringComparison.Ordinal))?.TipoFaseOrigemId;
    }

    private static FieldError Recusa(DomainError erro) => new("calculoId", erro);
}
