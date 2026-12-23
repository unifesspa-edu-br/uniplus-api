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

/// <summary>Confere se o cálculo informado é de um resultado da fase da banca, se é o que vale agora e se chegou ao fim.</summary>
internal sealed class ConferenciaDoCalculoDoParecer(ILeitorDoCalculoDasInscricoes calculos, ILeitorDoUltimoCalculoDaClassificacao ultimos)
{
    internal static FieldError InformadoInvalido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, "O cálculo informado não é de um resultado desta fase."));

    private static readonly FieldError Substituido = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoSubstituido, "Há um cálculo mais recente, ou o edital foi retificado. Atualize a consulta."));

    internal async Task<CalculoConferido> ConferirAsync(
        EmitirPareceresDaClassificacaoCommand command, ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        // Sem cálculo informado, a recusa já saiu com as do que foi declarado no pedido.
        if (command.CalculoId == Guid.Empty)
            return new(null, null, []);
        CalculoDaClassificacao? calculo = await calculos.LerAsync(command.ProcessoSeletivoId, command.CalculoId, inscricaoIds, ct).ConfigureAwait(false);
        if (calculo is null || LugarNaFase(calculo, command.AtoAutorizado.TipoFaseOrigemId, versao.Configuracao) is not { } lugar)
            return new(null, null, [InformadoInvalido]);
        if (!await EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false))
            return new(calculo, lugar, [Substituido]);
        return new(calculo, lugar, calculo.RecusaPorNaoTerChegadoAoFim() is { } recusa ? [Recusa(recusa)] : []);
    }

    private async Task<bool> EhOQueValeAgoraAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        if (calculo.VersaoConfiguracaoId != versao.VersaoConfiguracaoId)
            return false;
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item, ct).ConfigureAwait(false);
        return ultimo?.Id == calculo.Id;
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

    private static LugarDaDecisao? LugarNaFase(CalculoDaClassificacao calculo, Guid tipoFaseOrigemId, ConfiguracaoPublicada configuracao)
    {
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyCollection<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        return LugarDaDecisao.DoItemDoEdital(calculo.ItemDoEdital) is { } lugar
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
