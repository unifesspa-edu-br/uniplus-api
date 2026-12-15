namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed class ListaDeConferenciaMappingsTests
{
    [Fact]
    public void ToDto_CondicoesOmitidasEVazias_PreservaEstadosEOrdem()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar("LISTA", "Lista", null,
            [new("primeiro", "Primeiro"), new("segundo", "Segundo")]).Value!;
        using Contexto contexto = new();
        contexto.Entry(lista.Itens.Last()).Property(item => item.CondicoesDeclaradas).CurrentValue = true;
        ListaDeConferenciaDto dto = lista.ToDto();
        dto.Itens.Select(static item => item.Chave).Should().Equal("primeiro", "segundo");
        dto.Itens[0].Condicoes.Should().BeNull();
        dto.Itens[1].Condicoes.Should().BeEmpty();
    }

    private sealed class Contexto : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ItemDaListaDeConferencia>().HasKey(item => item.Id);
            modelBuilder.Entity<ItemDaListaDeConferencia>().Ignore(item => item.Chave);
            modelBuilder.Entity<ItemDaListaDeConferencia>().Ignore(item => item.Condicoes);
            modelBuilder.Entity<ItemDaListaDeConferencia>().Ignore(item => item.Predicado);
        }
    }
}
