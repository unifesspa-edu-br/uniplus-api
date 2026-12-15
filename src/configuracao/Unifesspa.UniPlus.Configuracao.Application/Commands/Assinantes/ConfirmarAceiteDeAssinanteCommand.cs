namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A pessoa autenticada confirma o aceite da revisão que viu, pela referência do convite recebido.</summary>
public sealed record ConfirmarAceiteDeAssinanteCommand(Guid Referencia, string? CpfDaConta, string? Emissor, string? CodigoDaConta, int? RevisaoInformada) : ICommand<Result>;
