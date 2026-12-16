namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorrecoesDosAtosDoProcessoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CadeiaDaPublicacao_CadeiaLinear_DevolveOriginalSeguidoDasCorrecoesEmOrdem()
    {
        AtoDoProcesso original = Criar();
        AtoDoProcesso primeira = Criar(corrigido: original.Id);
        AtoDoProcesso segunda = Criar(corrigido: primeira.Id);

        CorrecoesDosAtosDoProcesso.De([segunda, original, primeira]).CadeiaDaPublicacao(original)
            .Should().Equal(original, primeira, segunda);
    }

    [Fact]
    public void SeguirAPartirDe_CadeiaLinear_DevolveDaMaisAntigaParaAMaisRecente()
    {
        AtoDoProcesso original = Criar();
        AtoDoProcesso primeira = Criar(corrigido: original.Id);
        AtoDoProcesso segunda = Criar(corrigido: primeira.Id);

        CorrecoesDosAtosDoProcesso.De([segunda, original, primeira]).SeguirAPartirDe(original)
            .Should().Equal(primeira, segunda);
    }

    [Fact]
    public void SeguirAPartirDe_SemCorrecao_DevolveVazio()
    {
        AtoDoProcesso original = Criar();

        CorrecoesDosAtosDoProcesso.De([original]).SeguirAPartirDe(original).Should().BeEmpty();
    }

    [Fact]
    public void SeguirAPartirDe_CicloDeAtos_TerminaAoRepetir()
    {
        Guid primeiroId = Guid.CreateVersion7();
        Guid segundoId = Guid.CreateVersion7();
        AtoDoProcesso primeiro = Criar(primeiroId, segundoId);
        AtoDoProcesso segundo = Criar(segundoId, primeiroId);

        CorrecoesDosAtosDoProcesso.De([primeiro, segundo]).SeguirAPartirDe(primeiro).Should().Equal(segundo);
    }

    [Fact]
    public void SeguirAPartirDe_CorrecoesConcorrentes_DesempataPorDataEOrdemDeRegistro()
    {
        AtoDoProcesso original = Criar();
        AtoDoProcesso maisRecente = Criar(corrigido: original.Id, publicadoEm: Agora.AddMinutes(1));
        AtoDoProcesso maiorOrdem = Criar(corrigido: original.Id, ordem: 2);
        AtoDoProcesso menorOrdem = Criar(corrigido: original.Id, ordem: 1);

        CorrecoesDosAtosDoProcesso.De([maisRecente, maiorOrdem, menorOrdem]).SeguirAPartirDe(original)
            .Should().Equal(menorOrdem);
    }

    [Fact]
    public void SeguirAPartirDe_CorrecaoDeOutraPublicacao_NaoInclui()
    {
        AtoDoProcesso original = Criar();
        AtoDoProcesso outra = Criar();
        AtoDoProcesso correcao = Criar(corrigido: outra.Id);

        CorrecoesDosAtosDoProcesso.De([outra, correcao]).SeguirAPartirDe(original).Should().BeEmpty();
    }

    private static AtoDoProcesso Criar(Guid? id = null, Guid? corrigido = null, DateTimeOffset? publicadoEm = null, long ordem = 0)
    {
        NovoAtoDoProcesso novo = new(
            AtoId: id ?? Guid.CreateVersion7(), ProcessoSeletivoId: Guid.CreateVersion7(),
            TipoCodigo: "AVISO", TipoNome: "Aviso", Numero: "3/2026", DataDoAto: new DateOnly(2026, 12, 10),
            Assinante: "Diretor", IdentificadorNoEnderecoWebDaUnidadeAdministradora: "ceps",
            IdentificadorLegivelDoProcesso: "processo", DocumentoPrincipalId: Guid.CreateVersion7(), Anexos: [],
            AtoCorrigidoId: corrigido, MotivoDaCorrecao: corrigido is null ? null : "Correção",
            PoliticaDeDivulgacaoConfirmadaPorContaId: null);
        AtoDoProcesso ato = AtoDoProcesso.Registrar(novo, publicadoEm ?? Agora).Value!;
        using ContextoDosAtos contexto = new();
        contexto.Entry(ato).Property(a => a.OrdemDeRegistro).CurrentValue = ordem;
        return ato;
    }
    private sealed class ContextoDosAtos : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseNpgsql("Host=localhost;Database=teste");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.Anexos);
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.PublicacaoComContexto);
            modelBuilder.Entity<AtoDoProcesso>().Ignore(a => a.PreliminaresDoDefinitivo);
        }
    }
}
