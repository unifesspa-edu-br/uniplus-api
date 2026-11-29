namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Remove (soft-delete) um tipo de fase pelo seu <c>Id</c>.</summary>
public sealed record RemoverTipoFaseCommand(Guid Id) : ICommand<Result>;
