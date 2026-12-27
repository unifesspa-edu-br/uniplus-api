namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class AtribuicaoDoJulgamentoNoModeloTests
{
    private const string Tabela = "atribuicoes_do_julgamento";

    [Theory]
    [InlineData("ux_atribuicoes_do_julgamento_primeira", "atribuicao_anterior_id IS NULL", "julgamento_id")]
    [InlineData("ux_atribuicoes_do_julgamento_anterior", "atribuicao_anterior_id IS NOT NULL", "atribuicao_anterior_id", "julgamento_id")]
    public void Atribuicao_TemUmaPrimeiraEUmaSucessoraPorAnterior(string nome, string filtro, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, nome);

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().Be(filtro);
        indice.Colunas.Should().Equal(colunas);
    }

    [Theory]
    [InlineData("fk_atribuicoes_do_julgamento_julgamento", "JulgamentoId")]
    [InlineData("fk_atribuicoes_do_julgamento_designacao", "DesignacaoId")]
    [InlineData("fk_atribuicoes_do_julgamento_anterior", "AtribuicaoAnteriorId", "JulgamentoId")]
    public void Vinculos_ConferemOJulgamentoEADesignacao(string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(AtribuicaoDoJulgamento)).GetForeignKeys()
            .Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void Restricoes_ExigemJustificativaNaTroca()
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDoJulgamento), "ck_atribuicoes_do_julgamento_justificativa")
            .Should().Be("atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL OR assumida_por_substituicao");
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDoJulgamento), "ck_atribuicoes_do_julgamento_anterior")
            .Should().Be("atribuicao_anterior_id <> id");
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDoJulgamento), "ck_atribuicoes_do_julgamento_cifra")
            .Should().Be(RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
    }

    /// <summary>Sem isso, a atribuição nova encontrada pela navegação seria gravada como alteração, que o banco recusa.</summary>
    [Fact]
    public void Identificador_VemDoDominio() =>
        ModeloDaSelecao.Propriedade(typeof(AtribuicaoDoJulgamento), "Id").ValueGenerated.Should().Be(ValueGenerated.Never);

    [Fact]
    public void Atribuicao_GuardaAJustificativaEmBytesEDescreveTodasAsColunas()
    {
        ModeloDaSelecao.PropriedadeDaColuna(Tabela, "justificativa_cifrada").GetColumnType().Should().Be("bytea");
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(AtribuicaoDoJulgamento), Tabela).Should().HaveCount(9);
    }
}
