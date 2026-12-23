namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDoApontamentoDeErro
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        Mapeamento(ApontamentoDaClassificacaoErrorCodes.TextoInvalido, StatusCodes.Status422UnprocessableEntity, "Texto do erro inválido"),
        Mapeamento(ApontamentoDaClassificacaoErrorCodes.AlvoIncompleto, StatusCodes.Status422UnprocessableEntity, "Inscrição e curso incompletos"),
        Mapeamento(ApontamentoDaClassificacaoErrorCodes.Repetido, StatusCodes.Status409Conflict, "Erro já apontado"),
        Mapeamento(ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado, StatusCodes.Status409Conflict, "Resultado já publicado"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Mapeamento(string codigo, int status, string titulo) =>
        new(codigo, new DomainErrorMapping(status, codigo, titulo));
}
