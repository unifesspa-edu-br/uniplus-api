namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal sealed class ResultadosDasAvaliacoesRepository(UniPlusDbContext context) : IResultadosDasAvaliacoesRepository
{
    public void AdicionarVarios(IReadOnlyCollection<ResultadoDaAvaliacao> resultados)
    {
        ArgumentNullException.ThrowIfNull(resultados);
        context.ResultadosDasAvaliacoes.AddRange(resultados);
    }
}
