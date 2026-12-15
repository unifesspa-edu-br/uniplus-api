namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A pessoa autenticada confirma o aceite da revisão que viu, pela referência do convite recebido. A forma do
/// <c>If-Match</c> viaja com o comando porque só se recusa depois de conferir o convite e a conta: sem revisão informada
/// e com forma conforme, a precondição é requerida; com forma malformada, a recusa é de formato.
/// </summary>
public sealed record ConfirmarAceiteDeAssinanteCommand(
    Guid Referencia, string? CpfDaConta, string? Emissor, string? CodigoDaConta, int? RevisaoInformada,
    FormaDoIfMatch FormaDoIfMatch = FormaDoIfMatch.Conforme) : ICommand<Result>;

/// <summary>Se o cabeçalho <c>If-Match</c> recebido tem o formato de uma única revisão forte (ausente também é conforme).</summary>
public enum FormaDoIfMatch
{
    /// <summary>Ausente ou uma única revisão forte.</summary>
    Conforme = 0,

    /// <summary>Fora do formato de uma única revisão forte.</summary>
    Malformada = 1,
}
