namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que impede gerar o documento do resultado, abrir os arquivos dele ou publicar o resultado de um item do edital.</summary>
internal static class ErrosDaPublicacaoDoResultado
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        Impedida(PublicacaoDoResultadoErrorCodes.CalculoAusente, "Classificação não calculada"),
        Impedida(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado, "Cálculo da classificação desatualizado"),
        Impedida(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, "O cálculo da classificação não chegou ao fim"),
        Impedida(PublicacaoDoResultadoErrorCodes.InscricoesSemParecer, "Inscrições sem parecer da banca"),
        new(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado, new DomainErrorMapping(
            StatusCodes.Status409Conflict, PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado, "Resultado já publicado")),
        Impedida(PublicacaoDoResultadoErrorCodes.DocumentoComAnexosDemais, "Documento com anexos demais"),
        Impedida(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado, "Documento do resultado não gerado"),
        Impedida(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado, "Documento do resultado desatualizado"),
        Impedida(PublicacaoDoResultadoErrorCodes.ListaNaoSeAplica, "A publicação não recebe o documento do resultado"),
        Impedida(PublicacaoDoResultadoErrorCodes.AssinanteDefinidoNaGeracao, "Quem assina vem do documento do resultado"),
        .. DosArquivos(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosArquivos() =>
    [
        Impedida(PublicacaoDoResultadoErrorCodes.ArquivoInformadoInvalido, "Arquivo informado inválido"),
        Impedida(PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido, "Arquivo assinado substituído"),
        Impedida(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado, "Faltam arquivos assinados"),
        Impedida(PublicacaoDoResultadoErrorCodes.ArquivoApagado, "Arquivo não disponível"),
    ];

    private static KeyValuePair<string, DomainErrorMapping> Impedida(string codigo, string titulo) =>
        new(codigo, new(StatusCodes.Status422UnprocessableEntity, codigo, titulo));
}
