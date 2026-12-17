namespace Unifesspa.UniPlus.Infrastructure.Core.Authentication;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// A consulta de conta pelo CPF sem Keycloak configurado: o ambiente sobe normalmente e quem consulta recebe a falha
/// controlada, nunca a resposta de «sem conta».
/// </summary>
internal sealed partial class ContasPorCpfDesligada(ILogger<ContasPorCpfDesligada> logger) : IContasPorCpf
{
    public Task<ContaEncontrada?> ObterAsync(Cpf cpf, CancellationToken cancellationToken)
    {
        LogConsultaDesligada(logger);
        return Task.FromException<ContaEncontrada?>(new ContasIndisponiveisException());
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A consulta de conta pelo CPF está desligada: não há Keycloak configurado em ContasPorCpf:BaseUrl.")]
    private static partial void LogConsultaDesligada(ILogger logger);
}
