namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class AtribuicaoDaAvaliacaoNoModeloTests
{
    private const string Tabela = "atribuicoes_da_avaliacao";

    [Theory]
    [InlineData("ux_atribuicoes_da_avaliacao_primeira", "atribuicao_anterior_id IS NULL", "avaliacao_id")]
    [InlineData("ux_atribuicoes_da_avaliacao_anterior", "atribuicao_anterior_id IS NOT NULL", "atribuicao_anterior_id", "avaliacao_id")]
    public void Atribuicao_TemUmaPrimeiraEUmaSucessoraPorAnterior(string nome, string filtro, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, nome);

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().Be(filtro);
        indice.Colunas.Should().Equal(colunas);
    }

    [Theory]
    [InlineData(typeof(AtribuicaoDaAvaliacao), "fk_atribuicoes_da_avaliacao_avaliacao", "AvaliacaoId")]
    [InlineData(typeof(AtribuicaoDaAvaliacao), "fk_atribuicoes_da_avaliacao_designacao", "DesignacaoId")]
    [InlineData(typeof(AtribuicaoDaAvaliacao), "fk_atribuicoes_da_avaliacao_anterior", "AtribuicaoAnteriorId", "AvaliacaoId")]
    [InlineData(typeof(AvaliacaoDaConvocacao), "fk_avaliacoes_da_convocacao_designacao", "DesignacaoId")]
    [InlineData(typeof(AvaliacaoDaConvocacao), "fk_avaliacoes_da_convocacao_atribuicao_vigente", "AtribuicaoVigenteId", "Id", "DesignacaoId")]
    public void Vinculos_ConferemAAvaliacaoEADesignacao(Type entidade, string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void Restricoes_ExigemJustificativaNaTrocaEQuemAvaliaComAtribuicao()
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDaAvaliacao), "ck_atribuicoes_da_avaliacao_justificativa")
            .Should().Be("atribuicao_anterior_id IS NULL OR justificativa_cifrada IS NOT NULL");
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDaAvaliacao), "ck_atribuicoes_da_avaliacao_anterior")
            .Should().Be("atribuicao_anterior_id <> id");
        ModeloDaSelecao.SqlDaRestricao(typeof(AtribuicaoDaAvaliacao), "ck_atribuicoes_da_avaliacao_cifra")
            .Should().Be(RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
        ModeloDaSelecao.SqlDaRestricao(typeof(AvaliacaoDaConvocacao), "ck_avaliacoes_da_convocacao_quem_avalia")
            .Should().Be("num_nonnulls(designacao_id, atribuicao_vigente_id) IN (0, 2)");
    }

    [Fact]
    public void Avaliacao_TemIndiceDosCadastrosDeCadaDesignacao()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("avaliacoes_da_convocacao", "ix_avaliacoes_da_convocacao_designacao");

        indice.Filtro.Should().Be("designacao_id IS NOT NULL");
        indice.Colunas.Should().Equal("designacao_id");
    }

    [Fact]
    public void Atribuicao_GuardaAJustificativaEmBytesEDescreveTodasAsColunas()
    {
        ModeloDaSelecao.PropriedadeDaColuna(Tabela, "justificativa_cifrada").GetColumnType().Should().Be("bytea");
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(AtribuicaoDaAvaliacao), Tabela).Should().HaveCount(8);
    }
}
