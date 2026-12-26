namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.Commands.Convocacoes;
using Application.DTOs;

using Authorization;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Verificação do vínculo dos convocados de uma chamada.</summary>
[ApiController]
[Authorize]
public sealed class VinculosDosConvocadosController(ICommandBus commandBus, IDomainErrorMapper mapper) : ControllerBase
{
    /// <summary>
    /// Verifica os convocados ainda sem resposta, até 500 por pedido. Devolve quantos foram verificados e quantos faltam;
    /// repita o pedido enquanto houver pendentes. Nunca informa quem tem vínculo. A resposta guardada não é consultada de novo.
    /// </summary>
    [HttpPost("processos-seletivos/{processoSeletivoId:guid}/fases/{faseId:guid}/chamadas/{chamadaId:guid}/convocacoes/consulta-de-vinculo")]
    [EndpointName("VerificarVinculoDosConvocados")]
    [ExigeConsultaDeConvocadosNaFase]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "consulta-de-vinculo-dos-convocados", Versions = [1])]
    [ProducesResponseType(typeof(VerificacaoDosConvocadosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Verificar(Guid processoSeletivoId, Guid faseId, Guid chamadaId, CancellationToken cancellationToken)
    {
        Result<VerificacaoDosConvocadosDto> resultado = await commandBus
            .Send(new VerificarVinculoDosConvocadosCommand(processoSeletivoId, faseId, chamadaId), cancellationToken)
            .ConfigureAwait(false);
        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(mapper);
    }
}
