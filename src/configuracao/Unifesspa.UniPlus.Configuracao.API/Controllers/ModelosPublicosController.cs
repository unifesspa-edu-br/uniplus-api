namespace Unifesspa.UniPlus.Configuracao.API.Controllers;

using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;

[ApiController]
public sealed class ModelosPublicosController(IQueryBus queries, IOptions<JsonOptions> json) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("modelos-documento")]
    [EndpointName("ListarModelosPublicos")]
    [VendorMediaType(Resource = "modelo-documento", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<ModeloPublicoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Listar([FromHeader(Name = "If-None-Match")] string? ifNoneMatch, CancellationToken cancellationToken)
    {
        ListaPublicaDeModelos lista = await queries.Send(new ListarModelosPublicos(), cancellationToken).ConfigureAwait(false);
        return lista.CopiaPendente ? RespostaComCopiaPendente(lista.Modelos) : RespostaCompleta(lista.Modelos, ifNoneMatch);
    }

    private OkObjectResult RespostaComCopiaPendente(IReadOnlyList<ModeloPublicoDto> modelos)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Remove("ETag");
        return Ok(modelos);
    }

    private IActionResult RespostaCompleta(IReadOnlyList<ModeloPublicoDto> modelos, string? ifNoneMatch)
    {
        byte[] conteudo = JsonSerializer.SerializeToUtf8Bytes(modelos, json.Value.JsonSerializerOptions);
        string selo = $"\"{Convert.ToHexStringLower(SHA256.HashData(conteudo))}\"";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.ETag = selo;
        return SeloDeEntidade.IfNoneMatchCoincide(ifNoneMatch, selo) ? StatusCode(StatusCodes.Status304NotModified) : Ok(modelos);
    }
}
