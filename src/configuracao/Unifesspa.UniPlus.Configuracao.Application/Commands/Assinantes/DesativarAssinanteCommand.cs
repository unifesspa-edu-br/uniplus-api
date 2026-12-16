namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Desativa o cadastro, conservando o aceite já dado.</summary>
public sealed record DesativarAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch) : ICommand<Result<AssinanteDto>>;
