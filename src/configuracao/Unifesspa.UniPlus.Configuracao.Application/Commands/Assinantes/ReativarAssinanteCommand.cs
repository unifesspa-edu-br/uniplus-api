namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Reativa o cadastro e abre um aceite novo.</summary>
public sealed record ReativarAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch) : ICommand<Result<AssinanteDto>>;
