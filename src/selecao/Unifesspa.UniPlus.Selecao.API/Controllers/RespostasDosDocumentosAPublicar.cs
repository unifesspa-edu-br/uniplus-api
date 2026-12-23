namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.DocumentosAPublicar;
using Application.DTOs;
using Application.Queries.DocumentosAPublicar;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As respostas do envio dos arquivos a publicar, iguais nas rotas do processo e nas da fase: o que muda entre elas é a
/// rota, a autorização e o que se pede.
/// </summary>
internal static class RespostasDosDocumentosAPublicar
{
    internal static IActionResult ResponderLista(
        this ControllerBase controlador, Result<ListarDocumentosAPublicarResult> resultado, IDomainErrorMapper mapper) =>
        resultado.IsSuccess ? controlador.Ok(resultado.Value!.Items) : resultado.ToActionResult(mapper);

    internal static IActionResult ResponderEnvioIniciado(
        this ControllerBase controlador, Result<IniciarEnvioDoDocumentoAPublicarDto> resultado, IDomainErrorMapper mapper) =>
        resultado.IsSuccess
            ? controlador.StatusCode(StatusCodes.Status201Created, resultado.Value)
            : resultado.ToActionResult(mapper);

    internal static IActionResult ResponderEnvioConfirmado(
        this ControllerBase controlador, Result<DocumentoAPublicarDto> resultado, IDomainErrorMapper mapper) =>
        resultado.IsSuccess ? controlador.Ok(resultado.Value) : resultado.ToActionResult(mapper);

    internal static IActionResult ResponderRemocao(this ControllerBase controlador, Result resultado, IDomainErrorMapper mapper) =>
        resultado.IsSuccess ? controlador.NoContent() : resultado.ToActionResult(mapper);

    /// <summary>
    /// A URL assinada é uma credencial de acesso ao arquivo e vai com <c>no-store</c>: guardada em cache de proxy ou no
    /// histórico do navegador, ela continuaria abrindo o arquivo sem passar por autorização de novo.
    /// </summary>
    internal static IActionResult ResponderAcesso(
        this ControllerBase controlador, Result<AcessoDocumentoAPublicarDto> resultado, IDomainErrorMapper mapper)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(mapper);
        }

        controlador.Response.Headers.CacheControl = "no-store";
        return controlador.Ok(resultado.Value);
    }
}
