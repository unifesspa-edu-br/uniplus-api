namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A pessoa autenticada confirma o aceite da revisão que viu, pela referência do convite recebido. A situação do
/// <c>If-Match</c> viaja com o comando porque só se recusa depois de conferir o convite e a conta: ausente pede a
/// precondição (428), malformada recusa o formato (400) e informada traz a revisão a conferir.
/// </summary>
public sealed record ConfirmarAceiteDeAssinanteCommand(
    Guid Referencia, string? CpfDaConta, string? Emissor, string? CodigoDaConta, IfMatchDoCadastro IfMatch)
    : ICommand<Result>;
