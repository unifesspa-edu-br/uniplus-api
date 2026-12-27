namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Encaminha os recursos de um julgamento.</summary>
public sealed record EncaminharRecursoCommand(JulgamentoSobAcesso Alvo) : ICommand<Result>
{
    public override string ToString() => nameof(EncaminharRecursoCommand);
}
