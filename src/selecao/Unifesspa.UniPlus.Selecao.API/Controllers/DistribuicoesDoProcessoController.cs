namespace Unifesspa.UniPlus.Selecao.API.Controllers;

using Application.DTOs;
using Application.Queries.ProcessosSeletivos;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Formatting;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Kernel.Results;

[ApiController]
[Route("processos-seletivos/{id:guid}/distribuicoes")]
[Authorize]
public sealed class DistribuicoesDoProcessoController : ControllerBase
{
    private readonly IQueryBus _queryBus;
    private readonly IDomainErrorMapper _mapper;
    private readonly IResourceLinksBuilder<DistribuicoesDoProcessoDto> _construtorDeLinks;

    public DistribuicoesDoProcessoController(IQueryBus queryBus, IDomainErrorMapper mapper, IResourceLinksBuilder<DistribuicoesDoProcessoDto> construtorDeLinks)
    {
        _queryBus = queryBus;
        _mapper = mapper;
        _construtorDeLinks = construtorDeLinks;
    }

    [HttpGet]
    [EndpointName("ObterDistribuicoesDoProcesso")]
    [EndpointSummary("Obtém as distribuições das inscrições do processo seletivo")]
    [EndpointDescription("Retorna inscrições enviadas e não canceladas por oferta, opção e modalidade, com vagas e candidatos por vaga. candidatosPorVaga é nulo quando não há vaga. A primeira e a segunda opção usam as mesmas vagas da oferta e suas taxas não se somam. Do cadastro atual vêm apenas o id e o código do curso e o id, a sigla e o nome do campus; o nome e o grau do curso, a cidade, os turnos, o regime e o código da oferta vêm da cópia congelada na publicação. Curso e campus ficam nulos quando a oferta não existe mais no cadastro; campus também fica nulo quando o local não tem campus. Nenhum dado de candidato é devolvido.")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [VendorMediaType(Resource = "distribuicoes-do-processo", Versions = [1])]
    [ProducesResponseType(typeof(DistribuicoesDoProcessoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status406NotAcceptable)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Result<DistribuicoesDoProcessoDto> resultado = await _queryBus
            .Send(new ObterDistribuicoesDoProcessoQuery(id), cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
            return resultado.ToActionResult(_mapper);

        DistribuicoesDoProcessoDto distribuicoes = resultado.Value!;
        IReadOnlyDictionary<string, string> links = _construtorDeLinks.Build(distribuicoes);
        return Ok(distribuicoes with { Links = new(links["self"], links["processo"]) });
    }
}
