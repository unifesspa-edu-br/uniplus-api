namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Que permissão deixa ler os cadastros da banca: a de avaliar e, na banca que decide por votação, também a de conduzir, porque quem a preside
/// acompanha a votação mesmo sem votar. As duas pedem a designação na banca.
/// </summary>
internal static class PermissaoDeLerOsCadastros
{
    /// <summary>Registra a permissão que permite a leitura ou cada negativa quando nenhuma permite.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static Task<ResultadoDoAcesso> ExigirAsync(
        IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken) =>
        ExigenciaDeAlgumaAlternativa.ExigirComTodasAsNegativasAsync(verificador, processoId, QueBastam(ato), cancellationToken);

    /// <summary>Se a pessoa pode ler, sem registrar acesso.</summary>
    internal static Task<ResultadoDoAcesso> PodeAsync(
        IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken) =>
        ExigenciaDeAlgumaAlternativa.PodeAsync(verificador, processoId, QueBastam(ato), cancellationToken);

    private static AlternativaDeAcesso[] QueBastam(AtoAutorizadoDaBanca ato) => ato.DecidePorVotacao
        ? [new(ato, PermissaoSelecao.AvaliacoesAvaliar), new(ato, PermissaoSelecao.AvaliacoesConduzir)]
        : [new(ato, PermissaoSelecao.AvaliacoesAvaliar)];
}
