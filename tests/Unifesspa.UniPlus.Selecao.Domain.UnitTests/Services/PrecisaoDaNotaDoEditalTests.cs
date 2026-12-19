namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PrecisaoDaNotaDoEditalTests
{
    [Theory]
    [InlineData(RegraDeArredondamentoDaNota.Truncar, 2, 1.23)]
    [InlineData(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, 4, 1.2346)]
    public void Da_ComPrecisaoDeclarada_RecuperaRegraECasas(RegraDeArredondamentoDaNota regra, int casas, decimal esperado)
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De(regra.Codigo(), "v1", new string('a', 64)),
            CasasArredondamento = casas,
        };
        var precisao = PrecisaoDaNotaDoEdital.Da(ConfiguracaoClassificacao.Criar(declaracao).Value!);
        precisao.Should().Be(new PrecisaoDaNotaDoEdital(regra, casas));
        var media = new MediaPonderada(1.23456m, 1m);
        precisao!.Cortar(media).Should().Be(esperado).And.Be(CorteDaNota.NaPrecisao(media, regra, casas));
    }

    [Fact]
    public void Da_SemClassificacao_DevolveNulo() => PrecisaoDaNotaDoEdital.Da(null).Should().BeNull();

    [Fact]
    public void Da_ClassificacaoImportada_DevolveNulo()
    {
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoImportada()).Value!;
        PrecisaoDaNotaDoEdital.Da(classificacao).Should().BeNull();
    }

    [Fact]
    public void Da_RegraDesconhecida_DevolveNulo()
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De("REGRA_DESCONHECIDA", "v1", new string('a', 64)),
        };
        PrecisaoDaNotaDoEdital.Da(ConfiguracaoClassificacao.Criar(declaracao).Value!).Should().BeNull();
    }
    [Fact]
    public void DaOuMaisPrecisa_ClassificacaoAusenteOuImportada_UsaMaiorPrecisao()
    {
        PrecisaoDaNotaDoEdital esperada = new(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, NotaFinal.Escala);
        PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(null).Should().Be(esperada);
        ConfiguracaoClassificacao importada = ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoImportada()).Value!;
        PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(importada).Should().Be(esperada);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void DaOuMaisPrecisa_CasasForaDoIntervalo_UsaMaiorPrecisao(int casas)
    {
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada()).Value!;
        using ContextoDaClassificacao contexto = new();
        contexto.Entry(classificacao).Property(c => c.CasasArredondamento).CurrentValue = casas;
        PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(classificacao).Should().Be(PrecisaoDaNotaDoEdital.MaisPrecisaDoSistema);
    }

    [Fact]
    public void DaOuMaisPrecisa_RegraDesconhecida_UsaMaiorPrecisao()
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De("REGRA_DESCONHECIDA", "v1", new string('a', 64)),
        };
        PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(ConfiguracaoClassificacao.Criar(declaracao).Value!)
            .Should().Be(PrecisaoDaNotaDoEdital.MaisPrecisaDoSistema);
    }

    [Fact]
    public void DaOuMaisPrecisa_PrecisaoValida_UsaPrecisaoDeclarada()
    {
        DeclaracaoDaClassificacao declaracao = ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with
        {
            RegraArredondamento = ReferenciaRegra.De(RegraDeArredondamentoDaNota.Truncar.Codigo(), "v1", new string('a', 64)),
            CasasArredondamento = 2,
        };
        PrecisaoDaNotaDoEdital.DaOuMaisPrecisa(ConfiguracaoClassificacao.Criar(declaracao).Value!)
            .Should().Be(new PrecisaoDaNotaDoEdital(RegraDeArredondamentoDaNota.Truncar, 2));
    }
    private sealed class ContextoDaClassificacao : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<ConfiguracaoClassificacao> classificacao = modelBuilder.Entity<ConfiguracaoClassificacao>();
            classificacao.Ignore(c => c.RegraCalculo);
            classificacao.Ignore(c => c.RegraArredondamento);
            classificacao.Ignore(c => c.RegraOrdemAlocacao);
            classificacao.Ignore(c => c.RegrasEliminacao);
            classificacao.Ignore(c => c.QuadroPesoAreaEnem);
        }
    }
}
