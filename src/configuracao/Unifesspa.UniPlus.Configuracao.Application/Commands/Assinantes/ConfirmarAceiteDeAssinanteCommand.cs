namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A pessoa autenticada confirma o aceite da revisão que viu, pela referência do convite recebido. A situação do
/// <c>If-Match</c> viaja com o comando porque só se recusa depois de conferir o convite e a conta: ausente pede a
/// precondição (428), malformada recusa o formato (400) e informada traz a revisão a conferir.
/// </summary>
public sealed record ConfirmarAceiteDeAssinanteCommand(
    Guid Referencia, string? CpfDaConta, string? Emissor, string? CodigoDaConta, FormaDoIfMatch FormaDoIfMatch, int? RevisaoInformada)
    : ICommand<Result>;

/// <summary>O que a requisição trouxe no cabeçalho <c>If-Match</c>.</summary>
public enum FormaDoIfMatch
{
    /// <summary>O cabeçalho não veio.</summary>
    Ausente = 0,

    /// <summary>Uma única revisão forte, com o número em <c>RevisaoInformada</c>.</summary>
    Informada = 1,

    /// <summary>Veio, mas não é uma única revisão forte.</summary>
    Malformada = 2,
}
