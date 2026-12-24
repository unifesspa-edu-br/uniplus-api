namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDoParecerDaClassificacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        Mapeamento(ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, StatusCodes.Status422UnprocessableEntity, "Cálculo informado inválido"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.CalculoSubstituido, StatusCodes.Status409Conflict, "Cálculo substituído"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.ItensDescumpridosInvalidos, StatusCodes.Status422UnprocessableEntity, "Item do edital inválido"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.ItensDescumpridosNaoAdmitidos, StatusCodes.Status422UnprocessableEntity, "Itens do edital não admitidos"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.CausasDiferentes, StatusCodes.Status422UnprocessableEntity, "Causas de eliminação diferentes"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.FiltroDeSentidoInvalido, StatusCodes.Status400BadRequest, "Filtro de sentido inválido"),
        Mapeamento(ParecerDaClassificacaoErrorCodes.FiltroDeSituacaoInvalido, StatusCodes.Status400BadRequest, "Filtro de situação do parecer inválido"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Mapeamento(string codigo, int status, string titulo) =>
        new(codigo, new DomainErrorMapping(status, codigo, titulo));
}
