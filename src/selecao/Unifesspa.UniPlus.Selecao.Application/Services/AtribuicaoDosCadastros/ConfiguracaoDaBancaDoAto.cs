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
        Guid processoId, Guid versaoDaChamadaId, CancellationToken cancellationToken)
    {
        ConfiguracaoVigente versao = await VersaoDaChamadaAsync(configuracoes, processoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false);
        return BancaQueAnalisaCadastros.QueDistribui(versao.Configuracao, ato.Vinculos.BancaId);
    }

    /// <summary>A banca na versão que a chamada segue, ou nula quando, nessa versão, ninguém assume cadastros nela.</summary>
    /// <exception cref="InvalidOperationException">A versão que a chamada segue não pôde ser lida.</exception>
    internal static async Task<BancaDaEtapa?> BancaDaChamadaParaAssumirAsync(ConfiguracaoVigenteDoProcesso configuracoes, AtoAutorizadoDaBanca ato,
        Guid processoId, Guid versaoDaChamadaId, CancellationToken cancellationToken) => BancaEmQueSeAssumeCadastro.Buscar(
            (await VersaoDaChamadaAsync(configuracoes, processoId, versaoDaChamadaId, cancellationToken).ConfigureAwait(false)).Configuracao, ato.Vinculos.BancaId);

    /// <summary>As versões que as chamadas seguem, por identificador, cada uma lida uma só vez.</summary>
    /// <exception cref="InvalidOperationException">Uma das versões não pôde ser lida.</exception>
    internal static async Task<IReadOnlyDictionary<Guid, ConfiguracaoVigente>> VersoesDasChamadasAsync(
        ConfiguracaoVigenteDoProcesso configuracoes, Guid processoId, IEnumerable<Guid> versaoIds, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ConfiguracaoVigente> versoes = [];
        foreach (Guid versaoId in versaoIds.Distinct())
        {
            versoes[versaoId] = await VersaoDaChamadaAsync(configuracoes, processoId, versaoId, cancellationToken).ConfigureAwait(false);
        }

        return versoes;
    }

    /// <summary>A versão que a chamada segue.</summary>
    /// <exception cref="InvalidOperationException">A versão não pôde ser lida.</exception>
    private static async Task<ConfiguracaoVigente> VersaoDaChamadaAsync(
        ConfiguracaoVigenteDoProcesso configuracoes, Guid processoId, Guid versaoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(processoId, versaoId, cancellationToken).ConfigureAwait(false);
        return versao.IsSuccess
            ? versao.Value!
            : throw new InvalidOperationException($"A configuração que a chamada segue não pôde ser lida ({versao.Error!.Code}).");
    }
}
