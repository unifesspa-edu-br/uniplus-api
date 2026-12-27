namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede calcular a classificação de um processo e o que recusa a consulta dos cálculos registrados.</summary>
internal static class ErrosDoCalculoDaClassificacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() => [.. DoCalculo(), .. DasEntradas(), .. DaConsulta()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoCalculo() =>
    [
        Impedido(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, "O item do edital não divulga o resultado da classificação"),
        Impedido(CalculoDaClassificacaoErrorCodes.CalculoLocalNaoPrevisto, "O edital não prevê o cálculo da classificação pelo sistema"),
        Impedido(CalculoDaClassificacaoErrorCodes.RegraSemCalculo, "O sistema não calcula uma regra declarada no edital"),
        Impedido(CalculoDaClassificacaoErrorCodes.HomologacaoDasInscricoesSemCalculo, "O sistema ainda não calcula a classificação depois da homologação das inscrições"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasEntradas() =>
    [
        Impedido(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente, "Há conflito do INEP sem decisão da banca"),
        Impedido(CalculoDaClassificacaoErrorCodes.ConsultaDoInepIncompleta, "A consulta ao INEP ainda não terminou"),
        Impedido(CalculoDaClassificacaoErrorCodes.InscricaoSemModalidade, "Há inscrição sem modalidade de concorrência em um curso escolhido"),
        Impedido(CalculoDaClassificacaoErrorCodes.NotaDaEtapaAusente, "Há inscrição sem nota em um curso escolhido"),
        Impedido(CalculoDaClassificacaoErrorCodes.NotaDivergeDosPesosVigentes, "Há nota calculada com pesos diferentes dos atuais"),
        Impedido(CalculoDaClassificacaoErrorCodes.DadoDeDesempateAusente, "Falta o dado que o critério de desempate compara"),
        Impedido(CalculoDaClassificacaoErrorCodes.LinhasDoInepEliminadas, "Há inscrição com todas as linhas do INEP eliminadas em um curso escolhido"),
        Impedido(CalculoDaClassificacaoErrorCodes.CursoDaListaDeEsperaAusente, "Há inscrição sem vaga e sem a indicação do curso da lista de espera"),
        Impedido(CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada, "Importação das notas não confirmada"),
        Impedido(CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar, "Há decisão de recurso sobre nota ainda não processada"),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaConsulta() =>
    [
        Recusado(StatusCodes.Status404NotFound, CalculoDaClassificacaoErrorCodes.CalculoNaoEncontrado, "Cálculo da classificação não encontrado"),
        Recusado(StatusCodes.Status400BadRequest, CalculoDaClassificacaoErrorCodes.CausaDaPendenciaInvalida, "A causa da pendência não foi informada ou não existe"),
        Recusado(StatusCodes.Status404NotFound, CalculoDaClassificacaoErrorCodes.CursoForaDoCalculo, "O curso não faz parte do cálculo da classificação"),
        Recusado(StatusCodes.Status404NotFound, CalculoDaClassificacaoErrorCodes.PessoaNaoEncontradaNoCurso, "A pessoa não foi encontrada no curso"),
        Recusado(StatusCodes.Status422UnprocessableEntity, CalculoDaClassificacaoErrorCodes.SituacaoNoCursoInvalida, "A situação no curso não existe"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Impedido(string codigo, string titulo) =>
        Recusado(StatusCodes.Status422UnprocessableEntity, codigo, titulo);

    private static KeyValuePair<string, DomainErrorMapping> Recusado(int status, string codigo, string titulo) =>
        new(codigo, new DomainErrorMapping(status, codigo, titulo));
}
