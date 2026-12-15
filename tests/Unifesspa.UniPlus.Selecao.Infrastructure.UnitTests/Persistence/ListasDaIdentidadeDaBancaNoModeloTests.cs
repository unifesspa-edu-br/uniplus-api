namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ListasDaIdentidadeDaBancaNoModeloTests
{
    [Theory]
    [InlineData("ItensDeConferencia", "itens_de_conferencia_da_banca")]
    [InlineData("ModalidadesDaConvocacao", "modalidades_da_banca")]
    public void Listas_NoModelo_PertencemAIdentidadeComAcessoPorCampo(string navegacao, string tabela)
    {
        INavigation propriedade = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).FindNavigation(navegacao)!;
        IEntityType entidade = propriedade.TargetEntityType;
        propriedade.GetPropertyAccessMode().Should().Be(PropertyAccessMode.Field);
        propriedade.FieldInfo!.Name.Should().Be(navegacao == "ItensDeConferencia" ? "_itensDeConferencia" : "_modalidadesDaConvocacao");
        entidade.GetTableName().Should().Be(tabela);
        IForeignKey chave = entidade.GetForeignKeys().Single();
        chave.Properties.Select(p => p.Name).Should().Equal("BancaId");
        chave.PrincipalEntityType.ClrType.Should().Be<IdentidadeDaBanca>();
        chave.PrincipalKey.Properties.Select(p => p.Name).Should().Equal("Id");
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
    }

    [Fact]
    public void Itens_NoModelo_TemChaveColunasIndiceERestricao()
    {
        const string tabela = "itens_de_conferencia_da_banca";
        IEntityType entidade = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).FindNavigation("ItensDeConferencia")!.TargetEntityType;
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal("Id");
        entidade.GetKeys().Should().ContainSingle();
        entidade.GetIndexes().Should().ContainSingle().Which.Properties.Select(p => p.Name).Should().Equal("BancaId");
        entidade.GetCheckConstraints().Should().ContainSingle().Which.Sql.Should().Be("posicao >= 1");
        ConferirColunas(tabela, "banca_id", "id", "chave_local", "texto", "posicao", "condicoes_declaradas");
        ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "texto").LarguraMaxima.Should().Be(500);
        ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "chave_local").LarguraMaxima.Should().Be(ChaveLocal.ComprimentoMaximo);
    }

    [Fact]
    public void Modalidades_NoModelo_TemChaveColunasIndiceERestricoes()
    {
        const string tabela = "modalidades_da_banca";
        IEntityType entidade = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).FindNavigation("ModalidadesDaConvocacao")!.TargetEntityType;
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal("BancaId", "Codigo");
        entidade.GetKeys().Should().ContainSingle();
        entidade.GetIndexes().Should().ContainSingle().Which.GetDatabaseName().Should().Be("ix_modalidades_da_banca_origem");
        entidade.GetCheckConstraints().Select(c => c.Sql).Should().BeEquivalentTo(
            "modalidade_origem_id <> '00000000-0000-0000-0000-000000000000'", "posicao >= 1");
        ConferirColunas(tabela, "banca_id", "modalidade_codigo", "modalidade_origem_id", "posicao");
        ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == "modalidade_codigo").LarguraMaxima.Should().Be(ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo);
    }

    [Fact]
    public void Identidade_NoModelo_TemIndicadorDeModalidadesObrigatorioEComentado()
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas("bancas").Single(c => c.Nome == "filtro_de_modalidades_declarado");
        coluna.Anulavel.Should().BeFalse();
        coluna.Comentario.Should().NotBeNullOrWhiteSpace();
    }

    private static void ConferirColunas(string tabela, params string[] nomes)
    {
        IReadOnlyList<ColunaDoModelo> colunas = ModeloDaSelecao.Colunas(tabela);
        colunas.Select(c => c.Nome).Should().BeEquivalentTo(nomes);
        colunas.Should().OnlyContain(c => !c.Anulavel && !string.IsNullOrWhiteSpace(c.Comentario));
    }
}
