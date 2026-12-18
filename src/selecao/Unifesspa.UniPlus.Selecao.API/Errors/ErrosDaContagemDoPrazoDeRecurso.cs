namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

internal static class ErrosDaContagemDoPrazoDeRecurso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura, "O calendário não cobre o prazo de recurso")),
    ];
}
