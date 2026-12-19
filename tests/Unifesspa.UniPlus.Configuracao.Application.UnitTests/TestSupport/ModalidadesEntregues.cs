namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;

internal static class ModalidadesEntregues
{
    internal static IReadOnlyList<Modalidade> Todas()
    {
        DbContextOptions<Contexto> options = new DbContextOptionsBuilder<Contexto>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        using Contexto contexto = new(options);
        contexto.Database.EnsureCreated();
        return contexto.Set<Modalidade>().AsNoTracking().ToList();
    }

    internal static Modalidade PorCodigo(string codigo) => Todas().Single(m => m.Codigo.Valor == codigo);

    private sealed class Contexto(DbContextOptions<Contexto> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.ApplyConfiguration(new ModalidadeConfiguration());
    }
}
