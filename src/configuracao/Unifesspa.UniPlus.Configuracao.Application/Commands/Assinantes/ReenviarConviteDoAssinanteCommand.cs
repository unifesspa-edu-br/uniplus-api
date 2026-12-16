namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Reenvia o convite de aceite, só a quem está ativo e com o aceite pendente.</summary>
public sealed record ReenviarConviteDoAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch) : ICommand<Result<AssinanteDto>>;
