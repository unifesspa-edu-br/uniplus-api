namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ResultadoDaAvaliacaoNoModeloTests
{
    private const string Tabela = "resultados_das_avaliacoes";

    [Fact]
    public void Resultado_NaoSeRepeteNaMesmaPublicacao()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, "ux_resultados_das_avaliacoes_ato_avaliacao");

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().BeNull();
        indice.Colunas.Should().Equal("ato_id", "avaliacao_id");
    }

    [Theory]
    [InlineData("fk_resultados_das_avaliacoes_ato", "AtoId")]
    [InlineData("fk_resultados_das_avaliacoes_avaliacao", "AvaliacaoId")]
    [InlineData("fk_resultados_das_avaliacoes_parecer", "ParecerId", "AvaliacaoId")]
    public void Vinculos_ExigemOParecerDaMesmaAvaliacao(string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(ResultadoDaAvaliacao)).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(static p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void Restricao_SoAceitaAOrigemQueExiste() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ResultadoDaAvaliacao), "ck_resultados_das_avaliacoes_origem")
            .Should().Be("origem IN ('PARECER')");

    [Fact]
    public void Parecer_EObrigatorio() =>
        ModeloDaSelecao.Colunas(Tabela).Single(static coluna => coluna.Nome == "parecer_id").Anulavel.Should().BeFalse();

    [Fact]
    public void Tabela_DescreveTodasAsColunas() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(ResultadoDaAvaliacao), Tabela).Should().HaveCount(5);
}
