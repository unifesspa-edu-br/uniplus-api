namespace Unifesspa.UniPlus.Selecao.API.Hateoas;

using Microsoft.AspNetCore.Routing;

using Unifesspa.UniPlus.Infrastructure.Core.Hateoas;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

internal sealed class DistribuicoesDoProcessoLinksBuilder(LinkGenerator gerador) : IResourceLinksBuilder<DistribuicoesDoProcessoDto>
{
    public IReadOnlyDictionary<string, string> Build(DistribuicoesDoProcessoDto distribuicoes)
    {
        ArgumentNullException.ThrowIfNull(distribuicoes);
        object valores = new { id = distribuicoes.ProcessoSeletivoId };
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["self"] = gerador.GetPathByAction(nameof(DistribuicoesDoProcessoController.Obter), "DistribuicoesDoProcesso", valores)
                ?? throw new InvalidOperationException("Não foi possível obter o endereço das distribuições."),
            ["processo"] = gerador.GetPathByAction(nameof(ProcessoSeletivoController.ObterPorId), "ProcessoSeletivo", valores)
                ?? throw new InvalidOperationException("Não foi possível obter o endereço do processo."),
        };
    }
}
