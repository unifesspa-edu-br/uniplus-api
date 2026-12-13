namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ModalidadesDaBancaNoModeloTests
{
    [Theory]
    [InlineData(typeof(BancaRequerida), "modalidades_da_banca_de_fase", "bancas_requeridas", "BancaRequeridaId")]
    [InlineData(typeof(BancaDaEtapa), "modalidades_da_banca_de_etapa", "bancas_da_etapa", "BancaDaEtapaId")]
    public void Modalidades_NoModelo_TemChaveFkCheckIndiceENomesCurtos(Type banca, string tabela, string tabelaDaBanca, string donoId)
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(banca).FindNavigation("ModalidadesDaConvocacao")!.TargetEntityType;
        entidade.GetTableName().Should().Be(tabela);
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal(donoId, "Codigo");

        IForeignKey fk = entidade.GetForeignKeys().Single();
        fk.PrincipalEntityType.ClrType.Should().Be(banca);
        fk.PrincipalEntityType.GetTableName().Should().Be(tabelaDaBanca);
        fk.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);

        entidade.GetIndexes().Should().ContainSingle().Which.GetDatabaseName().Should().Be($"ix_{tabela}_origem");
        entidade.GetKeys().Should().ContainSingle("só a chave primária; a origem única é restrição adiada de script");
        entidade.GetCheckConstraints().Should().ContainSingle().Which.Sql.Should().Be("modalidade_origem_id <> '00000000-0000-0000-0000-000000000000'");
    }

    [Theory]
    [InlineData("modalidades_da_banca_de_fase", "banca_requerida_id")]
    [InlineData("modalidades_da_banca_de_etapa", "banca_da_etapa_id")]
    public void Colunas_NoModelo_CodigoEOrigemObrigatoriosSemChaveParaOCadastro(string tabela, string dono)
    {
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(tabela);

        colunas.Select(static c => c.Nome).Should().BeEquivalentTo(dono, "modalidade_codigo", "modalidade_origem_id");
        colunas.Single(c => c.Nome == "modalidade_codigo").LarguraMaxima.Should().Be(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo);
        colunas.Should().OnlyContain(static c => !c.Anulavel);
    }

    [Theory]
    [InlineData("bancas_requeridas")]
    [InlineData("bancas_da_etapa")]
    public void Banca_NoModelo_MarcaDoFiltroObrigatoriaSemValorPadrao(string tabela)
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "filtro_de_modalidades_declarado");

        coluna.Anulavel.Should().BeFalse();
    }
}
