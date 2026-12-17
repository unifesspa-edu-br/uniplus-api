namespace Unifesspa.UniPlus.Configuracao.API.Hateoas;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Configuracao.API.Controllers;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;

/// <summary>
/// Builder de <c>_links</c> hypermedia (HATEOAS Level 1, ADR-0029) para <see cref="TurmaDeIngressoDto"/>. Relação em V1:
/// <c>self</c>, que aponta a turma dentro da oferta.
/// </summary>
internal sealed class TurmaDeIngressoLinksBuilder : IResourceLinksBuilder<TurmaDeIngressoDto>
{
    private readonly LinkGenerator _linkGenerator;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public TurmaDeIngressoLinksBuilder(LinkGenerator linkGenerator, IHttpContextAccessor httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(linkGenerator);
        ArgumentNullException.ThrowIfNull(httpContextAccessor);
        _linkGenerator = linkGenerator;
        _httpContextAccessor = httpContextAccessor;
    }

    public IReadOnlyDictionary<string, string> Build(TurmaDeIngressoDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["self"] = ResolverPath(nameof(TurmasDeIngressoController.ObterPorId), new { ofertaId = dto.OfertaCursoId, turmaId = dto.Id }),
        };
    }

    private string ResolverPath(string action, object values)
    {
        const string controller = "TurmasDeIngresso";
        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        string? path = httpContext is not null
            ? _linkGenerator.GetPathByAction(httpContext, action: action, controller: controller, values: values)
            : _linkGenerator.GetPathByAction(action: action, controller: controller, values: values);

        return path
            ?? throw new InvalidOperationException(
                $"LinkGenerator não conseguiu resolver a rota para {action}. Verifique o registro do controller e o template de rota.");
    }
}
