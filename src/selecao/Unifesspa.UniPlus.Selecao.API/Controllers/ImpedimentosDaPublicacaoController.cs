namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Errors;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

/// <summary>O que impede publicar o resultado de um item do edital que decide a classificação.</summary>
[ApiController]
[Authorize]
[Route("processos-seletivos/{processoSeletivoId:guid}/produtos-previstos/{produtoId:guid}/impedimentos-da-publicacao")]
public sealed class ImpedimentosDaPublicacaoController(IQueryBus queryBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Diz se o resultado tem de ser o do cálculo, qual documento foi pedido e o que falta neles para a primeira publicação. Pode levar
    /// segundos, porque relê as inscrições.
    /// </summary>
    [HttpGet]
    [EndpointName("ObterImpedimentosDaPublicacaoDoResultado")]
    [ExigePermissaoNoItemDaClassificacao(PermissaoSelecao.DocumentosDaFasePublicar)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "impedimentos-da-publicacao-do-resultado", Versions = [1])]
    [ProducesResponseType(typeof(ImpedimentosDaPublicacaoDoResultadoDto), StatusCodes.Status200OK,
        Description = "Os impedimentos podem incluir a falta de arquivos assinados (uniplus.selecao.documento_do_resultado.sem_arquivo_assinado).")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable,
        Description = "O acesso não pôde ser registrado (uniplus.autorizacao.registro_de_acesso.falha_ao_gravar).")]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, Guid produtoId, CancellationToken cancellationToken)
    {
        Result<ImpedimentosDaPublicacaoDoResultadoDto> resultado = await queryBus.Send(new ObterImpedimentosDaPublicacaoQuery(processoSeletivoId,
            ExigePermissaoNoItemDaClassificacaoAttribute.ItemAutorizado(HttpContext)), cancellationToken).ConfigureAwait(false);
        return resultado.Value is { } impedimentos ? Ok(impedimentos.ComCodigosPublicos(mapper)) : resultado.ToActionResult(mapper);
    }
}
