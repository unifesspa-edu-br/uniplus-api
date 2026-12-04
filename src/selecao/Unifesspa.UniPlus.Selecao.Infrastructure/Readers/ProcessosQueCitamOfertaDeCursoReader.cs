namespace Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed class ProcessosQueCitamOfertaDeCursoReader(UniPlusDbContext contexto) : IProcessosQueCitamOfertaDeCursoReader
{
    public async Task<ProcessosQueCitamOfertaDeCurso> ListarAsync(
        Guid ofertaCursoOrigemId, int quantidadeListada, CancellationToken cancellationToken = default)
    {
        IQueryable<ProcessoSeletivo> citantes = contexto.ProcessosSeletivos.Where(processo => contexto.Set<ConfiguracaoDistribuicaoVagas>()
            .Any(vaga => vaga.ProcessoSeletivoId == processo.Id && vaga.OfertaCursoOrigemId == ofertaCursoOrigemId));
        List<ProcessoComEstado> encontrados = await ProjecaoDoEstadoDoProcesso.Projetar(citantes, contexto)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        string[] publicados = [.. encontrados.Where(static p => p.Estado.LeituraAberta)
            .Select(static p => p.Identificador!.Value.Valor).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        int naoPublicados = encontrados.Count(static p => !p.Estado.LeituraAberta);
        return new([.. publicados.Take(quantidadeListada)], publicados.Length, naoPublicados);
    }
}
