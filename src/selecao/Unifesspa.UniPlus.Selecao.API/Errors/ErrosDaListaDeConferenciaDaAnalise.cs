namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class ErrosDaListaDeConferenciaDaAnalise
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ListaDeConferenciaDaAnaliseErrorCodes.Indisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.lista_de_conferencia_indisponivel", "A lista de conferência não está disponível")),
        new(ListaDeConferenciaDaAnaliseErrorCodes.ComCondicao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.cadastro_de_bancas.lista_de_conferencia_com_condicao", "A lista de conferência tem item com condição")),
    ];
}
