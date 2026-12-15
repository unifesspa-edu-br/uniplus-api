namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class BancasDaPublicacaoNoModeloTests
{
    [Theory]
    [InlineData(typeof(BancaDaPublicacaoDaFase), typeof(ProdutoDaFase), "bancas_da_publicacao_da_fase")]
    [InlineData(typeof(BancaDaPublicacaoDaEtapa), typeof(ProdutoDaEtapa), "bancas_da_publicacao_da_etapa")]
    public void Vinculo_NoModelo_TemChavesColunasEComentarios(Type tipo, Type publicacao, string tabela)
    {
        ArgumentNullException.ThrowIfNull(tabela);
        IEntityType entidade = ModeloDaSelecao.Entidade(tipo);
        entidade.GetTableName().Should().Be(tabela);
        tabela.Length.Should().BeLessThanOrEqualTo(30);
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal("PublicacaoPrevistaId", "Chave");
        entidade.FindPrimaryKey()!.GetName()!.Length.Should().BeLessThanOrEqualTo(63);
        entidade.GetProperties().Should().OnlyContain(p => !string.IsNullOrWhiteSpace(p.GetComment()));
        ConferirFk(entidade, publicacao, "PublicacaoPrevistaId", DeleteBehavior.Cascade);
        ConferirFk(entidade, typeof(IdentidadeDaBanca), "BancaId", DeleteBehavior.Restrict);
        entidade.GetIndexes().Should().OnlyContain(i => i.GetDatabaseName()!.Length <= 63);
    }

    [Theory]
    [InlineData("bancas_da_publicacao_da_fase")]
    [InlineData("bancas_da_publicacao_da_etapa")]
    public void Colunas_NoModelo_ChaveEPosicaoObrigatoriasEIdentidadeAnulavel(string tabela)
    {
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(tabela);

        colunas.Select(static c => c.Nome).Should().BeEquivalentTo("publicacao_prevista_id", "banca_chave", "banca_id", "posicao");
        colunas.Single(c => c.Nome == "banca_chave").Anulavel.Should().BeFalse();
        colunas.Single(c => c.Nome == "banca_chave").LarguraMaxima.Should().Be(ChaveLocal.ComprimentoMaximo);
        colunas.Single(c => c.Nome == "posicao").Anulavel.Should().BeFalse();
        colunas.Single(c => c.Nome == "banca_id").Anulavel.Should().BeTrue();
        colunas.Single(c => c.Nome == "publicacao_prevista_id").Anulavel.Should().BeFalse();
    }

    [Theory]
    [InlineData(typeof(BancaDaPublicacaoDaFase), "bancas_da_publicacao_da_fase")]
    [InlineData(typeof(BancaDaPublicacaoDaEtapa), "bancas_da_publicacao_da_etapa")]
    public void Indices_NoModelo_IdentidadeConsultavelEParUnico(Type tipo, string tabela)
    {
        ModeloDaSelecao.Indice(tabela, $"ix_{tabela}_banca").Colunas.Should().Equal("banca_id");
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, $"ux_{tabela}_banca");
        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().BeNull();
        indice.Colunas.Should().Equal("publicacao_prevista_id", "banca_id");
        ModeloDaSelecao.Entidade(tipo).GetIndexes().Should().HaveCount(2);
        ModeloDaSelecao.Entidade(tipo).GetKeys().Should().ContainSingle("só a chave primária; a posição única é restrição adiada de script");
        ModeloDaSelecao.SqlDaRestricao(tipo, $"ck_{tabela}_posicao").Should().Be("posicao >= 1");
    }

    private static void ConferirFk(IEntityType entidade, Type principal, string propriedade, DeleteBehavior exclusao)
    {
        IForeignKey fk = entidade.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == principal);
        fk.Properties.Select(p => p.Name).Should().Equal(propriedade);
        fk.DeleteBehavior.Should().Be(exclusao);
        fk.GetConstraintName()!.Length.Should().BeLessThanOrEqualTo(63);
    }
}
