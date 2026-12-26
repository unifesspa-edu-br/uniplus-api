namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDaChamadaDoProcesso
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ChamadaDoProcessoErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound,
            "uniplus.selecao.chamada.nao_encontrada", "Chamada não encontrada")),
    ];
}
