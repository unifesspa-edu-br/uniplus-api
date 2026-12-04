namespace Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed class ProcessosQueCitamOfertaDeCursoReader(UniPlusDbContext contexto) : IProcessosQueCitamOfertaDeCursoReader
{
    public async Task<ProcessosQueCitamOfertaDeCurso> ListarAsync(
        Guid ofertaCursoOrigemId, int quantidadeListada, CancellationToken cancellationToken = default)
    {
        List<IdentificadorLegivel?> encontrados = await (from processo in contexto.ProcessosSeletivos.AsNoTracking()
                                                         join vaga in contexto.ConfiguracoesDistribuicaoVagas.AsNoTracking() on processo.Id equals vaga.ProcessoSeletivoId
                                                         where vaga.OfertaCursoOrigemId == ofertaCursoOrigemId
                                                         select processo.Identidade.IdentificadorLegivel).ToListAsync(cancellationToken).ConfigureAwait(false);
        string[] identificadores = [.. encontrados.Select(static identificador => identificador!.Value.Valor)
            .Order(StringComparer.Ordinal)];
        return new(identificadores.Length, [.. identificadores.Take(quantidadeListada)]);
    }
}
