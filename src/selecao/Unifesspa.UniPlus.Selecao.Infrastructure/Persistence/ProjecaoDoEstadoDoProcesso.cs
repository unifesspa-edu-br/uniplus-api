namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ProcessoComEstado
{
    public required Guid Id { get; init; }

    public required IdentificadorLegivel? Identificador { get; init; }

    public required EstadoDoProcesso Estado { get; init; }
}

internal static class ProjecaoDoEstadoDoProcesso
{
    internal static IQueryable<ProcessoComEstado> Projetar(IQueryable<ProcessoSeletivo> processos, UniPlusDbContext contexto) =>
        processos.AsNoTracking().Select(p => new ProcessoComEstado
        {
            Id = p.Id,
            Identificador = p.Identidade.IdentificadorLegivel,
            Estado = new EstadoDoProcesso(p.UnidadeAdministradoraOrigemId, p.Situacao,
                contexto.Set<VersaoConfiguracao>().Any(v => v.ProcessoSeletivoId == p.Id)),
        });
}
