namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.NotasDoEnem;
using Application.DTOs.NotasDoEnem;
using Application.Queries.NotasDoEnem;

using Contracts.Requests;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Geração e consulta dos envios de inscrições ao INEP por edição do ENEM. Cada operação decide o acesso no ato da banca que
/// consulta o INEP, na unidade responsável pela fase: gerar e baixar o arquivo exigem a presidência da banca, e consultar o
/// histórico, a designação a ela.
/// </summary>
[ApiController]
[EmiteEsperaEsgotadaPelaTrava]
[Authorize]
public sealed class EnviosAoInepController : ControllerBase
{
    private readonly ICommandBus _commandBus;
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public EnviosAoInepController(ICommandBus commandBus, IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _commandBus = commandBus;
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>Registra o envio da edição ao INEP e divide as inscrições em partes.</summary>
    /// <remarks>A resposta contém o envio e suas partes, sem CPFs. A chave de idempotência é obrigatória.</remarks>
    [HttpPost(RotasDaEdicaoDoEnem.Base + "/envios-ao-inep")]
    [EndpointName("GerarEnvioAoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.EnviosInepGerar)]
    [RequiresIdempotencyKey]
    [VendorMediaType(Resource = "envio-ao-inep", Versions = [1])]
    [EmiteHeader("Location", "Endereço do envio registrado.", Status = "201")]
    [ProducesResponseType(typeof(GeracaoDeEnvioDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, Description = "Outra requisição com a mesma Idempotency-Key ainda está em processamento, ou a configuração do processo mudou depois da autorização.")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GerarEnvio(
        Guid processoSeletivoId,
        Guid etapaId,
        string edicao,
        [FromBody] GerarEnvioAoInepRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        Result<GeracaoDeEnvioDto> resultado = await _commandBus
            .Send(ComandoDeGerar(processoSeletivoId, etapaId, edicao, request), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }

        GeracaoDeEnvioDto dto = resultado.Value!;
        return CreatedAtAction(nameof(ObterEnvio), new { processoSeletivoId, etapaId, edicao, envioId = dto.Id }, dto);
    }

    /// <summary>
    /// Lista as gerações do arquivo de envio ao INEP da edição, da mais recente para a mais antiga: quem
    /// gerou, quando, com que leiaute e quantos CPFs.
    /// </summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/envios-ao-inep")]
    [EndpointName("ListarEnviosAoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.EnviosDoInepConsultar)]
    [VendorMediaType(Resource = "envio-ao-inep", Versions = [1])]
    [ProducesResponseType(typeof(IEnumerable<GeracaoDeEnvioDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ListarEnvios(
        Guid processoSeletivoId, Guid etapaId, string edicao, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<GeracaoDeEnvioDto>> resultado = await _queryBus
            .Send(new ListarEnviosAoInepQuery(processoSeletivoId, etapaId, edicao, VersaoAutorizada()), cancellationToken)
            .ConfigureAwait(false);

        return ComSemCache(resultado);
    }

    /// <summary>Obtém uma geração do envio ao INEP e suas partes.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/envios-ao-inep/{envioId:guid}")]
    [EndpointName("ObterEnvioAoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.EnviosDoInepConsultar)]
    [VendorMediaType(Resource = "envio-ao-inep", Versions = [1])]
    [ProducesResponseType(typeof(GeracaoDeEnvioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ObterEnvio(
        Guid processoSeletivoId, Guid etapaId, string edicao, Guid envioId, CancellationToken cancellationToken)
    {
        Result<GeracaoDeEnvioDto> resultado = await _queryBus
            .Send(new ObterEnvioAoInepQuery(processoSeletivoId, etapaId, edicao, VersaoAutorizada(), envioId), cancellationToken)
            .ConfigureAwait(false);
        return ComSemCache(resultado);
    }

    /// <summary>Baixa o arquivo de uma parte do envio ao INEP.</summary>
    [HttpGet(RotasDaEdicaoDoEnem.Base + "/envios-ao-inep/{envioId:guid}/partes/{numero:int}/arquivo")]
    [EndpointName("BaixarArquivoDaParteDoEnvioAoInep")]
    [ExigeAtoDaBanca(PermissaoSelecao.EnviosInepGerar)]
    [Produces("text/plain")]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "text/plain")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> BaixarArquivoDaParte(
        Guid processoSeletivoId, Guid etapaId, string edicao, Guid envioId, int numero, CancellationToken cancellationToken)
    {
        Result<ArquivoDaParteDoEnvioDto> resultado = await _queryBus.Send(
            new ObterArquivoDaParteDoEnvioAoInepQuery(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.Ato(HttpContext), envioId, numero), cancellationToken)
            .ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return File(resultado.Value!.Conteudo, "text/plain; charset=utf-8", resultado.Value.NomeSugerido);
    }

    private IActionResult ComSemCache<T>(Result<T> resultado)
    {
        if (resultado.IsFailure)
        {
            return resultado.ToActionResult(_mapper);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(resultado.Value);
    }

    private Guid VersaoAutorizada() => AtoDaBancaNaRequisicao.VersaoConfiguracaoAutorizada(HttpContext);

    private GerarEnvioAoInepCommand ComandoDeGerar(Guid processoSeletivoId, Guid etapaId, string edicao, GerarEnvioAoInepRequest request) =>
        new(processoSeletivoId, etapaId, edicao, AtoDaBancaNaRequisicao.Ato(HttpContext), request.LeiauteCodigo, request.LeiauteVersao);
}
