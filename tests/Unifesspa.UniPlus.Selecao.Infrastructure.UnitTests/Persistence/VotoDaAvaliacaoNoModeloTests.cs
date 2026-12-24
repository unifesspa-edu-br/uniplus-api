namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class VotoDaAvaliacaoNoModeloTests
{
    [Theory]
    [InlineData("ux_votos_da_avaliacao_numero", "avaliacao_id", "numero_da_votacao", "numero_na_votacao")]
    [InlineData("ux_votos_da_avaliacao_lugar", "avaliacao_id", "numero_da_votacao", "lugar_id", "numero_no_lugar")]
    public void Registros_NaoSeRepetem(string nome, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("votos_da_avaliacao", nome);

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal(colunas);
    }

    [Theory]
    [InlineData("fk_votos_da_avaliacao_avaliacao", "AvaliacaoId")]
    [InlineData("fk_votos_da_avaliacao_lugar", "LugarId")]
    [InlineData("fk_votos_da_avaliacao_designacao", "DesignacaoDeQuemVotouId")]
    public void Vinculos_NaoApagamEmCascata(string nome, string propriedade)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(VotoDaAvaliacao)).GetForeignKeys()
            .Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedade);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Theory]
    [InlineData("ck_votos_da_avaliacao_cifra", "octet_length(conteudo_cifrado) > 0 AND octet_length(conteudo_cifrado) <= 10800")]
    [InlineData("ck_votos_da_avaliacao_marcacoes_cifra",
        "octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536")]
    [InlineData("ck_votos_da_avaliacao_conteudo",
        "num_nonnulls(conteudo_cifrado, marcacoes_cifradas) = CASE WHEN cardinality(comprovantes_lidos) = 0 THEN 0 ELSE 2 END "
        + "AND array_position(comprovantes_lidos, NULL) IS NULL")]
    public void Restricoes_ConferemOConteudoCifradoEOsComprovantes(string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(typeof(VotoDaAvaliacao), nome).Should().Be(sql);

    [Fact]
    public void Tabela_NaoTemColunaEmClaroComOSentidoEDescreveTodas()
    {
        IReadOnlyList<ColunaDoModelo> colunas =
            ComentariosDoModeloTests.ConferirTabelaEColunas(typeof(VotoDaAvaliacao), "votos_da_avaliacao");

        colunas.Select(static coluna => coluna.Nome).Should().BeEquivalentTo(
            "id", "avaliacao_id", "numero_da_votacao", "numero_na_votacao", "lugar_id", "numero_no_lugar",
            "designacao_de_quem_votou_id", "funcao_do_voto", "comprovantes_lidos", "conteudo_cifrado", "marcacoes_cifradas",
            "registrado_por_emissor", "registrado_por_conta_id", "registrado_em");
    }
}
