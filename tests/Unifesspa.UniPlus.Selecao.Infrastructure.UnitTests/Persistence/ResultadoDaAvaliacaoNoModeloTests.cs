namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ResultadoDaAvaliacaoNoModeloTests
{
    private const string Tabela = "resultados_das_avaliacoes";

    [Theory]
    [InlineData("ux_resultados_das_avaliacoes_ato_avaliacao", "avaliacao_id")]
    [InlineData("ux_resultados_das_avaliacoes_ato_convocacao", "convocacao_id")]
    public void Resultado_NaoSeRepeteNaMesmaPublicacao(string nome, string coluna)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, nome);

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().Be($"{coluna} IS NOT NULL");
        indice.Colunas.Should().Equal("ato_id", coluna);
    }

    [Fact]
    public void Inscricao_TemIndiceSoDeQuemNaoEnviou()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, "ix_resultados_das_avaliacoes_inscricao");

        indice.Unico.Should().BeFalse();
        indice.Filtro.Should().Be("inscricao_id IS NOT NULL");
        indice.Colunas.Should().Equal("inscricao_id");
    }

    [Theory]
    [InlineData("fk_resultados_das_avaliacoes_ato", "AtoId")]
    [InlineData("fk_resultados_das_avaliacoes_avaliacao", "AvaliacaoId")]
    [InlineData("fk_resultados_das_avaliacoes_parecer", "ParecerId", "AvaliacaoId")]
    [InlineData("fk_resultados_das_avaliacoes_presenca", "PresencaId")]
    [InlineData("fk_resultados_das_avaliacoes_inscricao", "InscricaoId")]
    public void Vinculos_ExigemOAtoAInscricaoEOParecerDaMesmaAvaliacao(string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(ResultadoDaAvaliacao)).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(static p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Theory]
    [InlineData("ck_resultados_das_avaliacoes_origem", "origem IN ('PARECER', 'SEM_ENVIO', 'FALTA')")]
    [InlineData("ck_resultados_das_avaliacoes_parecer", "(origem = 'PARECER') = (parecer_id IS NOT NULL)")]
    [InlineData("ck_resultados_das_avaliacoes_presenca", "(origem = 'FALTA') = (presenca_id IS NOT NULL)")]
    [InlineData("ck_resultados_das_avaliacoes_avaliacao", "(origem = 'SEM_ENVIO') = (avaliacao_id IS NULL)")]
    [InlineData("ck_resultados_das_avaliacoes_convocacao",
        "num_nonnulls(avaliacao_id, convocacao_id) = 1 AND (convocacao_id IS NULL) = (inscricao_id IS NULL)")]
    public void Restricoes_ConferemAOrigemOParecerEAConvocacao(string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ResultadoDaAvaliacao), nome).Should().Be(sql);

    [Fact]
    public void Tabela_DescreveTodasAsColunas() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(ResultadoDaAvaliacao), Tabela).Should().HaveCount(8);
}
