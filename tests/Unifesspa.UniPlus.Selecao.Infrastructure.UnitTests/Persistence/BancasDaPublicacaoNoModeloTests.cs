namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class BancasDaPublicacaoNoModeloTests
{
    [Theory]
    [InlineData(typeof(BancaDaPublicacaoDaFase), typeof(ProdutoDaFase), "bancas_da_publicacao_da_fase")]
    [InlineData(typeof(BancaDaPublicacaoDaEtapa), typeof(ProdutoDaEtapa), "bancas_da_publicacao_da_etapa")]
    public void Vinculo_NoModelo_TemChavesEComentarios(Type tipo, Type publicacao, string tabela)
    {
        ArgumentNullException.ThrowIfNull(tabela);
        IEntityType entidade = ModeloDaSelecao.Entidade(tipo);
        entidade.GetTableName().Should().Be(tabela);
        tabela.Length.Should().BeLessThanOrEqualTo(30);
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal("PublicacaoPrevistaId", "BancaId");
        entidade.FindPrimaryKey()!.GetName()!.Length.Should().BeLessThanOrEqualTo(63);
        entidade.GetProperties().Should().OnlyContain(p => !p.IsNullable && !string.IsNullOrWhiteSpace(p.GetComment()));
        ConferirFk(entidade, publicacao, "PublicacaoPrevistaId", DeleteBehavior.Cascade);
        ConferirFk(entidade, typeof(IdentidadeDaBanca), "BancaId", DeleteBehavior.Restrict);
        ModeloDaSelecao.Indice(tabela, $"ix_{tabela}_banca").Colunas.Should().Equal("banca_id", "publicacao_prevista_id");
        entidade.GetIndexes().Should().OnlyContain(i => i.GetDatabaseName()!.Length <= 63);
    }

    private static void ConferirFk(IEntityType entidade, Type principal, string propriedade, DeleteBehavior exclusao)
    {
        IForeignKey fk = entidade.GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == principal);
        fk.Properties.Select(p => p.Name).Should().Equal(propriedade);
        fk.DeleteBehavior.Should().Be(exclusao);
        fk.GetConstraintName()!.Length.Should().BeLessThanOrEqualTo(63);
    }
}
