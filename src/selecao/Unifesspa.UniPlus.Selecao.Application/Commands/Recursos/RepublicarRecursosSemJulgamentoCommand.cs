namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Envia de novo para julgamento os recursos que ficaram sem ele. A resposta é quantos foram enviados.</summary>
public sealed record RepublicarRecursosSemJulgamentoCommand : ICommand<Result<int>>;
