namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using System.Diagnostics.CodeAnalysis;

using Application.DTOs;
using Application.Queries.CapacidadesNaBanca;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Consulta do que a pessoa pode fazer, pelas bancas do processo, nos atos que dependem de designação.</summary>
[ApiController]
[Route("processos-seletivos/{processoSeletivoId:guid}/capacidades-na-banca")]
[Authorize]
[Tags("NotasDoEnem")]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "ASP.NET Core ControllerFeatureProvider só descobre controllers public; sem isso o MVC ignora a classe e nenhum endpoint é registrado.")]
public sealed class CapacidadesNaBancaController : ControllerBase
{
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;

    public CapacidadesNaBancaController(IQueryBus queryBus, IDomainErrorMapper mapper)
    {
        _queryBus = queryBus;
        _mapper = mapper;
    }

    /// <summary>
    /// Diz, para cada ato do INEP, para a decisão da homologação e para o parecer sobre a classificação, se a pessoa pode
    /// exercê-lo em ao menos uma banca do processo.
    /// Lista também as bancas em que a pessoa pode emitir parecer de homologação e as em que pode emitir parecer sobre a
    /// classificação, com fase, banca e nome. Só afirma que a pessoa pode atuar na banca, não que já há cálculo da classificação.
    /// Lista ainda as bancas de etapa em que ela pode ver os cadastros a avaliar, com fase, etapa, banca e nome, se conduz o trabalho
    /// da banca, o papel e o modo de deliberação.
    /// Lista ainda as bancas de etapa cuja agenda de sessões a pessoa pode abrir, e se em cada uma pode agendar e abrir os links.
    /// E as bancas em que a pessoa julga recurso, com fase, banca, nome e se ela preside o julgamento nelas.
    /// Não registra acesso e não vale como decisão: cada ato confere o acesso de novo, na edição e na ocorrência que pede.
    /// </summary>
    /// <remarks>
    /// Sem concessão, sem designação ou sem banca elegível não é erro: a capacidade vem falsa e a lista, vazia. O processo que
    /// não existe responde <c>404</c>.
    /// </remarks>
    [HttpGet]
    [EndpointName("ObterCapacidadesNaBanca")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "capacidades-na-banca", Versions = [1])]
    [ProducesResponseType(typeof(CapacidadesNaBancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        Result<CapacidadesNaBancaDto> resultado = await _queryBus
            .Send(new ObterCapacidadesNaBancaQuery(processoSeletivoId), cancellationToken)
            .ConfigureAwait(false);

        return resultado.IsSuccess ? Ok(resultado.Value) : resultado.ToActionResult(_mapper);
    }
}
