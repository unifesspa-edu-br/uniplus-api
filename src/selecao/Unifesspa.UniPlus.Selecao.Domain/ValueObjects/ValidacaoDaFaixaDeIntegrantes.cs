namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal static class ValidacaoDaFaixaDeIntegrantes
{
    internal static IEnumerable<FieldError> Violacoes(DeclaracaoDaDeliberacao declarada) =>
        declarada.FaixaDeIntegrantes is { } faixa
            ? [.. DosLimites(faixa), .. DaComposicao(declarada), .. DoModo(declarada)]
            : [];

    private static IEnumerable<FieldError> DosLimites(FaixaDeIntegrantes faixa) =>
        faixa.Minimo < 1 || faixa.Maximo < faixa.Minimo
            ? [Recusa(BancaErrorCodes.FaixaDeIntegrantesInvalida, "Informe limites positivos, com o mínimo menor ou igual ao máximo.")]
            : [];

    private static IEnumerable<FieldError> DaComposicao(DeclaracaoDaDeliberacao declarada) =>
        declarada.Integrantes.HasValue
            ? [Recusa(BancaErrorCodes.IntegrantesExatosComFaixa, "Declare o número exato de titulares ou a faixa de integrantes.")]
            : [];

    private static IEnumerable<FieldError> DoModo(DeclaracaoDaDeliberacao declarada) =>
        declarada.ModoConferido() is { } modo && (modo != ModoDeDeliberacao.AtoIndividual || declarada.Votacao.DeclaraAlgo())
            ? [Recusa(BancaErrorCodes.FaixaExigeAtoIndividualSemVotacao, "A faixa só é aceita em ato individual sem votação, inclusive no recurso.")]
            : [];

    private static FieldError Recusa(string codigo, string detalhe) =>
        new("faixaDeIntegrantes", new DomainError(codigo, detalhe));
}
