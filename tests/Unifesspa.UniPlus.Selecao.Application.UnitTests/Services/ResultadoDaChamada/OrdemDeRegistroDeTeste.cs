namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A ordem de registro de um ato, que só o banco atribui, dada pelo mapeamento e sem abrir conexão.</summary>
internal static class OrdemDeRegistroDeTeste
{
    internal static AtoDoProcesso ComOrdem(this AtoDoProcesso ato, long ordem)
    {
        using ContextoDosAtos contexto = new();
        contexto.Entry(ato).Property(static a => a.OrdemDeRegistro).CurrentValue = ordem;
        return ato;
    }

    private sealed class ContextoDosAtos : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.Anexos);
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.PublicacaoComContexto);
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.PreliminaresDoDefinitivo);
        }
    }
}
