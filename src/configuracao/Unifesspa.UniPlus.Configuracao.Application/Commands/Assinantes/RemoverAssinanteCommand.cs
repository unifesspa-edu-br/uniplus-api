namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Remove o cadastro de quem nunca aceitou o papel.</summary>
public sealed record RemoverAssinanteCommand(Guid UnidadeId, Guid Id, IfMatchDoCadastro IfMatch) : ICommand<Result>;
