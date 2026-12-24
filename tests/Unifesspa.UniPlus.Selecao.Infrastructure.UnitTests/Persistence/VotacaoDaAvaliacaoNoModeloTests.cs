namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class VotacaoDaAvaliacaoNoModeloTests
{
    [Theory]
    [InlineData("votacoes_da_avaliacao", "ux_votacoes_da_avaliacao_numero", "avaliacao_id", "numero")]
    [InlineData("integrantes_da_votacao", "ux_integrantes_da_votacao_ocupacao",
        "votacao_id", "lugar_id", "designacao_id", "integrou_de")]
    public void Registros_NaoSeRepetem(string tabela, string nome, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal(colunas);
    }

    [Fact]
    public void Votacao_PodeSerReferenciadaJuntoDaAvaliacao() =>
        ModeloDaSelecao.Entidade(typeof(VotacaoDaAvaliacao)).GetKeys()
            .Single(static chave => chave.GetName() == "uq_votacoes_da_avaliacao_avaliacao")
            .Properties.Select(static propriedade => propriedade.Name).Should().Equal("Id", "AvaliacaoId");

    [Theory]
    [InlineData(typeof(VotacaoDaAvaliacao), "fk_votacoes_da_avaliacao_avaliacao", "AvaliacaoId")]
    [InlineData(typeof(IntegranteDaVotacao), "fk_integrantes_da_votacao_votacao", "VotacaoId")]
    [InlineData(typeof(IntegranteDaVotacao), "fk_integrantes_da_votacao_lugar", "LugarId")]
    [InlineData(typeof(IntegranteDaVotacao), "fk_integrantes_da_votacao_designacao", "DesignacaoId")]
    [InlineData(typeof(ParecerDaBanca), "fk_pareceres_da_banca_designacao", "DesignacaoId")]
    public void Vinculos_NaoApagamEmCascata(Type entidade, string nome, string propriedade)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedade);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Theory]
    [InlineData(typeof(VotacaoDaAvaliacao), "ck_votacoes_da_avaliacao_numero", "numero >= 1")]
    [InlineData(typeof(VotacaoDaAvaliacao), "ck_votacoes_da_avaliacao_cifra",
        "octet_length(resultado_cifrado) > 0 AND octet_length(resultado_cifrado) <= 10800")]
    [InlineData(typeof(VotacaoDaAvaliacao), "ck_votacoes_da_avaliacao_encerrada_por",
        "(encerrada_por_emissor IS NULL) = (encerrada_por_conta_id IS NULL)")]
    [InlineData(typeof(IntegranteDaVotacao), "ck_integrantes_da_votacao_periodo", "integrou_de <= integrou_ate")]
    public void Restricoes_ConferemAsColunas(Type entidade, string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(entidade, nome).Should().Be(sql);

    [Fact]
    public void Votacao_NaoTemColunaEmClaroComOResultadoEDescreveTodas() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(VotacaoDaAvaliacao), "votacoes_da_avaliacao")
            .Select(static coluna => coluna.Nome).Should().BeEquivalentTo(
                "id", "avaliacao_id", "numero", "resultado_cifrado", "encerrada_por_emissor", "encerrada_por_conta_id",
                "encerrada_em");

    [Fact]
    public void Integrante_DescreveTodasAsColunas() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(IntegranteDaVotacao), "integrantes_da_votacao")
            .Select(static coluna => coluna.Nome).Should().BeEquivalentTo(
                "id", "votacao_id", "lugar_id", "designacao_id", "votou", "integrou_de", "integrou_ate");
}
