namespace Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Lugar">A fase ou a etapa do item do cálculo; nulo quando o cálculo não é de um resultado da fase da banca.</param>
internal sealed record CalculoConferido(CalculoDaClassificacao? Calculo, LugarDaDecisao? Lugar, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere se o cálculo sobre o qual a banca quer agir é de um resultado da fase dela e se é o que vale agora.</summary>
internal sealed class ConferenciaDoCalculoDaBanca(ILeitorDoCalculoDasInscricoes calculos, ILeitorDoUltimoCalculoDaClassificacao ultimos)
{
    internal static FieldError InformadoInvalido { get; } = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, "O cálculo informado não é de um resultado desta fase."));

    private static readonly FieldError Substituido = Recusa(new(
        ParecerDaClassificacaoErrorCodes.CalculoSubstituido, "Há um cálculo mais recente, ou o edital foi retificado. Atualize a consulta."));

    internal static FieldError Recusa(DomainError erro) => new("calculoId", erro);

    /// <summary>Sem cálculo informado não há recusa aqui: ela sai com as do que foi declarado no pedido.</summary>
    /// <param name="inscricaoIds">As inscrições cujas participações o cálculo traz.</param>
    internal async Task<CalculoConferido> ConferirAsync(Guid calculoId, AtoAutorizadoDaBanca ato, Guid processoId,
        ConfiguracaoVigente versao, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken ct)
    {
        if (calculoId == Guid.Empty)
            return new(null, null, []);
        CalculoDaClassificacao? calculo = await calculos.LerAsync(processoId, calculoId, inscricaoIds, ct).ConfigureAwait(false);
        if (calculo is null
            || LugaresDaClassificacaoNaFase.DoItem(calculo.ItemDoEdital, ato.TipoFaseOrigemId, versao.Configuracao) is not { } lugar)
            return new(null, null, [InformadoInvalido]);
        bool vale = await EhOQueValeAgoraAsync(calculo, versao, ct).ConfigureAwait(false);
        return new(calculo, lugar, vale ? [] : [Substituido]);
    }

    private async Task<bool> EhOQueValeAgoraAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        if (calculo.VersaoConfiguracaoId != versao.VersaoConfiguracaoId)
            return false;
        OcorrenciaDoItemDoEdital item = OcorrenciaDoItemDoEdital.Criar(calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item, ct).ConfigureAwait(false);
        return ultimo?.Id == calculo.Id;
    }
}
