namespace Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal sealed class ProcessosQueCitamCadastroReader(UniPlusDbContext contexto) : IProcessosQueCitamCadastroReader
{
    public async Task<ProcessosQueCitamCadastro> ListarAsync(
        CadastroCitadoPorProcesso cadastro, Guid origemId, int quantidadeListada, CancellationToken cancellationToken = default)
    {
        int rascunhos = cadastro == CadastroCitadoPorProcesso.Unidade
            ? await ContarRascunhosSemProcessoAsync(origemId, cancellationToken).ConfigureAwait(false) : 0;
        List<ProcessoComEstado> encontrados = await Consultar(cadastro, origemId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        string[] publicados = [.. encontrados.Where(static p => p.Estado.LeituraAberta)
            .Select(static p => p.Identificador!.Value.Valor).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        int naoPublicados = rascunhos + encontrados.Count(static p => !p.Estado.LeituraAberta);
        return new([.. publicados.Take(quantidadeListada)], publicados.Length, naoPublicados);
    }

    internal IQueryable<ProcessoComEstado> Consultar(CadastroCitadoPorProcesso cadastro, Guid origemId)
    {
        IQueryable<Guid> ids = ConsultasDeCadastrosCitados.Consultar(contexto, cadastro, origemId);
        IQueryable<ProcessoSeletivo> citantes = contexto.ProcessosSeletivos.Where(processo => ids.Contains(processo.Id));
        return ProjecaoDoEstadoDoProcesso.Projetar(citantes, contexto);
    }

    private Task<int> ContarRascunhosSemProcessoAsync(Guid origemId, CancellationToken cancellationToken)
    {
        IQueryable<Guid> ids = ConsultasDeCadastrosCitados.Consultar(contexto, CadastroCitadoPorProcesso.Unidade, origemId);
        IQueryable<Guid> citantes = contexto.ProcessosSeletivos.Where(p => ids.Contains(p.Id)).Select(p => p.Id);
        return contexto.Set<RascunhoDeProcessoSeletivo>().AsNoTracking()
            .CountAsync(r => r.UnidadeAdministradoraOrigemId == origemId && !citantes.Contains(r.Id), cancellationToken);
    }
}
