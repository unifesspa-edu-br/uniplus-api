namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Lê o edital em vigor e o cálculo pedido, e recusa a consulta que misturaria editais ou cálculos.</summary>
internal sealed class AberturaDaConsulta(ConfiguracaoVigenteDoProcesso configuracoes, ILeitorDoCalculoDasInscricoes calculos,
    ConferenciaDoCalculoDoParecer conferencia, TimeProvider relogio)
{
    /// <returns>O edital em vigor; a recusa, quando ele já não é o do acesso decidido.</returns>
    internal async Task<Result<ConfiguracaoVigente>> EditalAsync(
        Guid processoSeletivoId, AtoAutorizadoDaBanca ato, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(processoSeletivoId, relogio.GetUtcNow(), ct).ConfigureAwait(false);
        if (lida.IsFailure) return lida;
        return ato.RecusaPorConfiguracaoAlterada(lida.Value!.VersaoConfiguracaoId) is { } mudou
            ? Result<ConfiguracaoVigente>.Failure(mudou)
            : lida;
    }

    /// <summary>
    /// O cálculo pedido, sem as inscrições. Com um mais recente, a consulta é recusada: uma página nunca mistura dois cálculos. Se só o edital
    /// mudou, a consulta continua, embora o cálculo já não aceite parecer.
    /// </summary>
    internal async Task<Result<CalculoDaClassificacao>> CalculoAsync(
        Guid processoSeletivoId, AtoAutorizadoDaBanca ato, Guid calculoId, ConfiguracaoVigente versao, CancellationToken ct)
    {
        CalculoDaClassificacao? calculo = await calculos.LerAsync(processoSeletivoId, calculoId, [], ct).ConfigureAwait(false);
        if (calculo is null || ConferenciaDoCalculoDoParecer.LugarNaFase(calculo.ItemDoEdital, ato.TipoFaseOrigemId, versao.Configuracao) is null)
            return Result<CalculoDaClassificacao>.ValidationFailure([ConferenciaDoCalculoDoParecer.InformadoInvalido]);
        return await conferencia.EhOMaisRecenteAsync(calculo, ct).ConfigureAwait(false)
            ? Result<CalculoDaClassificacao>.Success(calculo)
            : Result<CalculoDaClassificacao>.ValidationFailure([ConferenciaDoCalculoDoParecer.Substituido]);
    }
}
