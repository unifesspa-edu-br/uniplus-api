namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As duas versões da configuração que regem o cadastro: a vigente, que deu o acesso, e a que a chamada dele segue.</summary>
internal static class ConfiguracaoDaBancaDoAto
{
    /// <summary>A recusa quando a versão vigente deixou de ser a que deu o acesso.</summary>
    internal static async Task<DomainError?> RecusaDaVersaoAsync(IProcessoSeletivoRepository processos, AtoAutorizadoDaBanca ato,
        Guid processoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? vigente = await processos.ObterVersaoVigenteAsync(processoId, instante, cancellationToken).ConfigureAwait(false);
        return ato.RecusaPorConfiguracaoAlterada(vigente?.Id ?? Guid.Empty);
    }

    /// <summary>A banca na versão que a chamada segue, ou nula quando, nessa versão, ela não avalia cadastros.</summary>
    /// <exception cref="InvalidOperationException">A versão que a chamada segue não pôde ser lida.</exception>
    internal static async Task<BancaDaEtapa?> BancaDaChamadaAsync(ConfiguracaoVigenteDoProcesso configuracoes, AtoAutorizadoDaBanca ato,
        Guid processoId, Guid versaoDaChamadaId, CancellationToken cancellationToken) => BancaQueAvaliaCadastros.Buscar(
            await LerDaChamadaAsync(configuracoes, processoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false), ato.Vinculos.BancaId);

    /// <summary>A banca na versão que a chamada segue, ou nula quando, nessa versão, ninguém assume cadastros nela.</summary>
    /// <exception cref="InvalidOperationException">A versão que a chamada segue não pôde ser lida.</exception>
    internal static async Task<BancaDaEtapa?> BancaDaChamadaParaAssumirAsync(ConfiguracaoVigenteDoProcesso configuracoes, AtoAutorizadoDaBanca ato,
        Guid processoId, Guid versaoDaChamadaId, CancellationToken cancellationToken) => BancaQueDistribuiCadastros.Buscar(
            await LerDaChamadaAsync(configuracoes, processoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false), ato.Vinculos.BancaId);

    private static async Task<ConfiguracaoPublicada> LerDaChamadaAsync(
        ConfiguracaoVigenteDoProcesso configuracoes, Guid processoId, Guid versaoDaChamadaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(processoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false);
        return versao.IsSuccess
            ? versao.Value!.Configuracao
            : throw new InvalidOperationException($"A configuração que a chamada segue não pôde ser lida ({versao.Error!.Code}).");
    }
}
