namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede calcular a classificação de um processo.</summary>
internal static class ErrosDoCalculoDaClassificacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        Impedido(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, "O item do edital não divulga o resultado da classificação"),
        Impedido(CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto, "O edital não prevê o cálculo da classificação pelo sistema"),
        Impedido(CalculoDaClassificacaoErrorCodes.RegraSemCalculo, "O sistema não calcula uma regra declarada no edital"),
        Impedido(CalculoDaClassificacaoErrorCodes.HomologacaoDasInscricoesSemCalculo, "O sistema ainda não calcula a classificação depois da homologação das inscrições"),
        new(CalculoDaClassificacaoErrorCodes.CausaDaPendenciaInvalida, new DomainErrorMapping(
            StatusCodes.Status400BadRequest, CalculoDaClassificacaoErrorCodes.CausaDaPendenciaInvalida, "A causa da pendência não foi informada ou não existe")),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Impedido(string codigo, string titulo) =>
        new(codigo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, codigo, titulo));
}
