namespace Unifesspa.UniPlus.Selecao.API.Hateoas;

using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

internal sealed class RascunhoDeProcessoSeletivoResumoLinksBuilder(LinkGenerator gerador) : IResourceLinksBuilder<RascunhoDeProcessoSeletivoResumoDto>
{
    public IReadOnlyDictionary<string, string> Build(RascunhoDeProcessoSeletivoResumoDto rascunho)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        object valores = new { id = rascunho.Id };
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["self"] = Endereco(nameof(RascunhosDeProcessosSeletivosConsultaController.Obter), valores),
            ["conformidade"] = Endereco(nameof(RascunhosDeProcessosSeletivosConsultaController.ObterConformidade), valores),
            ["conformidade_legal"] = Endereco(nameof(RascunhosDeProcessosSeletivosConsultaController.ObterConformidadeLegal), valores),
        };
    }

    private string Endereco(string acao, object valores) =>
        gerador.GetPathByAction(acao, RascunhosDeProcessosSeletivosConsultaController.NomeDoController, valores)
        ?? throw new InvalidOperationException($"Não foi possível obter o endereço da ação {acao}.");
}
