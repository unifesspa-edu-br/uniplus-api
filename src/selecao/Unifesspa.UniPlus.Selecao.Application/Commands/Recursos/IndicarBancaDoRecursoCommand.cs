namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Indica a banca dos recursos de um julgamento.</summary>
/// <param name="Alvo">O julgamento, com o acesso já conferido.</param>
/// <param name="BancaId">A banca pedida; nula quando o pedido não a informou.</param>
public sealed record IndicarBancaDoRecursoCommand(JulgamentoSobAcesso Alvo, Guid? BancaId) : ICommand<Result>
{
    public override string ToString() => nameof(IndicarBancaDoRecursoCommand);
}
