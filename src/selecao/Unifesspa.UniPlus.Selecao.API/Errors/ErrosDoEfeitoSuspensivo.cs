namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class ErrosDoEfeitoSuspensivo
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(EfeitoSuspensivoErrorCodes.AindaNaoAceito, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, EfeitoSuspensivoErrorCodes.AindaNaoAceito, "O efeito suspensivo do recurso ainda não é aceito")),
    ];
}
