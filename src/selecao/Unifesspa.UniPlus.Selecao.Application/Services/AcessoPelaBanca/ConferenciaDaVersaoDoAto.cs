namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere se a versão da configuração que vigora no instante é a que autorizou o ato da banca.</summary>
internal sealed class ConferenciaDaVersaoDoAto(ConfiguracaoVigenteDoProcesso configuracoes)
{
    internal async Task<Result<ConfiguracaoVigente>> ConferirAsync(AtoAutorizadoDaBanca ato, Guid processoId, DateTimeOffset instante, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(processoId, instante, ct).ConfigureAwait(false);
        DomainError? recusa = lida.IsFailure
            ? AtoAutorizadoDaBanca.ConfiguracaoMudou
            : ato.RecusaPorConfiguracaoAlterada(lida.Value!.VersaoConfiguracaoId);
        return recusa is null ? lida : Result<ConfiguracaoVigente>.Failure(recusa);
    }
}
