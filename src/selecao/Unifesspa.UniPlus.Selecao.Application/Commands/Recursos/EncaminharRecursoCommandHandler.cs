namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

public static class EncaminharRecursoCommandHandler
{
    public static Task<Result> Handle(EncaminharRecursoCommand command, EncaminhamentoPelaUnidade encaminhamento,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(verificador);
        return encaminhamento.EncaminharAsync(verificador, command.Alvo, cancellationToken);
    }
}
