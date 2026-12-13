namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ItensDeConferenciaNoModeloTests
{
    [Theory]
    [InlineData(typeof(BancaRequerida), "itens_de_conferencia_da_fase", "bancas_requeridas", "BancaRequeridaId", "banca_requerida_id")]
    [InlineData(typeof(BancaDaEtapa), "itens_de_conferencia_da_etapa", "bancas_da_etapa", "BancaDaEtapaId", "banca_da_etapa_id")]
    public void Itens_NoModelo_TemChaveFkCheckEColunas(Type banca, string tabela, string tabelaDaBanca, string donoId, string colunaDoDono)
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(banca).FindNavigation("ItensDeConferencia")!.TargetEntityType;

        entidade.GetTableName().Should().Be(tabela);
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal(donoId, "Chave");
        entidade.GetKeys().Should().ContainSingle("a unicidade da posição é restrição adiada de script");
        entidade.GetIndexes().Should().BeEmpty("a chave primária já começa pela banca");
        IForeignKey fk = entidade.GetForeignKeys().Single();
        fk.PrincipalEntityType.ClrType.Should().Be(banca);
        fk.PrincipalEntityType.GetTableName().Should().Be(tabelaDaBanca);
        fk.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        entidade.GetCheckConstraints().Should().ContainSingle().Which.Sql.Should().Be("posicao >= 1");
        ModeloDaSelecao.Colunas(tabela).Select(static c => c.Nome).Should().BeEquivalentTo(colunaDoDono, "chave_local", "texto", "posicao", "filtro_de_modalidades_declarado");
    }

    [Theory]
    [InlineData("itens_de_conferencia_da_fase")]
    [InlineData("itens_de_conferencia_da_etapa")]
    public void Colunas_NoModelo_TextoLimitadoEMarcaDoFiltroObrigatoriaSemValorPadrao(string tabela)
    {
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(tabela);

        colunas.Single(c => c.Nome == "texto").LarguraMaxima.Should().Be(500);
        colunas.Single(c => c.Nome == "chave_local").LarguraMaxima.Should().Be(ChaveLocal.ComprimentoMaximo);
        colunas.Should().OnlyContain(static c => !c.Anulavel);
    }

    [Theory]
    [InlineData(typeof(BancaRequerida), "modalidades_do_item_de_fase", "itens_de_conferencia_da_fase", "BancaRequeridaId")]
    [InlineData(typeof(BancaDaEtapa), "modalidades_do_item_de_etapa", "itens_de_conferencia_da_etapa", "BancaDaEtapaId")]
    public void ModalidadesDoItem_NoModelo_TemChaveFkCheckEIndice(Type banca, string tabela, string tabelaDoItem, string donoId)
    {
        IEntityType item = ModeloDaSelecao.Entidade(banca).FindNavigation("ItensDeConferencia")!.TargetEntityType;
        IEntityType entidade = item.FindNavigation("ModalidadesDaConvocacao")!.TargetEntityType;

        entidade.GetTableName().Should().Be(tabela);
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal(donoId, "ItemChave", "Codigo");
        IForeignKey fk = entidade.GetForeignKeys().Single();
        fk.PrincipalEntityType.GetTableName().Should().Be(tabelaDoItem);
        fk.Properties.Select(p => p.Name).Should().Equal(donoId, "ItemChave");
        fk.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        entidade.GetIndexes().Should().ContainSingle().Which.GetDatabaseName().Should().Be($"ix_{tabela}_origem");
        entidade.GetKeys().Should().ContainSingle("só a chave primária; a origem única é restrição adiada de script");
        entidade.GetCheckConstraints().Should().ContainSingle().Which.Sql.Should().Be("modalidade_origem_id <> '00000000-0000-0000-0000-000000000000'");
        ModeloDaSelecao.Colunas(tabela).Should().OnlyContain(static c => !c.Anulavel);
        ModeloDaSelecao.Colunas(tabela).Select(static c => c.Nome).Should().BeEquivalentTo("banca_id", "item_chave", "modalidade_codigo", "modalidade_origem_id");
    }
}
