namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ParecerDaBancaNoModeloTests
{
    [Theory]
    [InlineData("pareceres_da_banca", "ux_pareceres_da_banca_avaliacao_numero", null, "avaliacao_id", "numero")]
    [InlineData("pareceres_da_banca", "ux_pareceres_da_banca_substituido", "parecer_substituido_id IS NOT NULL", "parecer_substituido_id", "avaliacao_id")]
    [InlineData("itens_do_parecer", "ux_itens_do_parecer_exigencia_ocorrencia", null, "parecer_id", "exigencia_id", "ocorrencia_id")]
    [InlineData("devolucoes_da_avaliacao", "ux_devolucoes_da_avaliacao_parecer", null, "parecer_id", "avaliacao_id")]
    [InlineData("devolucoes_da_avaliacao", "ux_devolucoes_da_avaliacao_votacao", "votacao_id IS NOT NULL", "votacao_id", "avaliacao_id")]
    public void Registros_NaoSeRepetem(string tabela, string nome, string? filtro, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().Be(filtro);
        indice.Colunas.Should().Equal(colunas);
    }

    [Fact]
    public void Item_DaPropriaPessoaCandidata_TambemNaoSeRepete() =>
        ModeloDaSelecao.Entidade(typeof(ItemDoParecer)).GetIndexes()
            .Single(static indice => indice.GetDatabaseName() == "ux_itens_do_parecer_exigencia_ocorrencia").GetAreNullsDistinct().Should().BeFalse();

    [Theory]
    [InlineData(typeof(ParecerDaBanca), "fk_pareceres_da_banca_atribuicao", "AtribuicaoId", "AvaliacaoId", "DesignacaoId")]
    [InlineData(typeof(ParecerDaBanca), "fk_pareceres_da_banca_substituido", "ParecerSubstituidoId", "AvaliacaoId")]
    [InlineData(typeof(ItemDoParecer), "fk_itens_do_parecer_parecer", "ParecerId")]
    [InlineData(typeof(ItemDoParecer), "fk_itens_do_parecer_comprovante", "ComprovanteId")]
    [InlineData(typeof(DevolucaoDaAvaliacao), "fk_devolucoes_da_avaliacao_parecer", "ParecerId", "AvaliacaoId")]
    [InlineData(typeof(DevolucaoDaAvaliacao), "fk_devolucoes_da_avaliacao_votacao", "VotacaoId", "AvaliacaoId")]
    [InlineData(typeof(ParecerDaBanca), "fk_pareceres_da_banca_votacao", "VotacaoId", "AvaliacaoId")]
    [InlineData(typeof(AvaliacaoDaConvocacao), "fk_avaliacoes_da_convocacao_parecer_da_avaliacao", "ParecerVigenteId", "Id")]
    [InlineData(typeof(AvaliacaoDaConvocacao), "fk_avaliacoes_da_convocacao_parecer_vigente", "ParecerVigenteId", "Id", "DesignacaoId")]
    public void Vinculos_ConferemAAvaliacaoEQuemAssina(Type entidade, string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Theory]
    [InlineData(typeof(ParecerDaBanca), "ck_pareceres_da_banca_primeiro", "(numero = 1) = (parecer_substituido_id IS NULL)")]
    [InlineData(typeof(ParecerDaBanca), "ck_pareceres_da_banca_substituido", "parecer_substituido_id <> id")]
    [InlineData(typeof(ParecerDaBanca), "ck_pareceres_da_banca_comprovantes", "cardinality(comprovantes_conferidos) >= 1 AND array_position(comprovantes_conferidos, NULL) IS NULL")]
    [InlineData(typeof(ParecerDaBanca), "ck_pareceres_da_banca_atribuicao_ou_votacao", "num_nonnulls(atribuicao_id, votacao_id) = 1")]
    [InlineData(typeof(DevolucaoDaAvaliacao), "ck_devolucoes_da_avaliacao_parecer_ou_votacao", "num_nonnulls(parecer_id, votacao_id) = 1")]
    public void Restricoes_ConferemANumeracaoOsComprovantesEOQuePermiteAssinar(Type entidade, string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(entidade, nome).Should().Be(sql);

    [Fact]
    public void Votacao_AceitaMaisDeUmParecer_ParaCorrigirOTexto()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("pareceres_da_banca", "ix_pareceres_da_banca_votacao");

        indice.Unico.Should().BeFalse();
        indice.Colunas.Should().Equal("votacao_id", "avaliacao_id");
    }

    [Fact]
    public void ParecerVigente_NaoExigeAtribuicao_QueABancaQueVotaNaoTem() =>
        ModeloDaSelecao.Entidade(typeof(AvaliacaoDaConvocacao)).GetCheckConstraints().Select(static restricao => restricao.Name)
            .Should().Equal("ck_avaliacoes_da_convocacao_pre_analise", "ck_avaliacoes_da_convocacao_pre_analise_quem_avalia",
                "ck_avaliacoes_da_convocacao_quem_avalia");

    [Fact]
    public void ConteudosCifrados_DoParecerSemTeto_EOsDemaisComOTetoDoTipoDeles()
    {
        string doParecer = RestricaoDoTextoCifrado.NaoVazio("conteudo_cifrado");

        doParecer.Should().Be("octet_length(conteudo_cifrado) > 0");
        ModeloDaSelecao.SqlDaRestricao(typeof(ParecerDaBanca), "ck_pareceres_da_banca_cifra").Should().Be(doParecer);
        ModeloDaSelecao.SqlDaRestricao(typeof(ItemDoParecer), "ck_itens_do_parecer_cifra").Should().Be(doParecer);
        ModeloDaSelecao.SqlDaRestricao(typeof(ParecerDaBanca), "ck_pareceres_da_banca_marcacoes_cifra")
            .Should().Be("octet_length(marcacoes_cifradas) > 0 AND octet_length(marcacoes_cifradas) <= 65536");
        ModeloDaSelecao.SqlDaRestricao(typeof(DevolucaoDaAvaliacao), "ck_devolucoes_da_avaliacao_cifra")
            .Should().Be(RestricaoDoTextoCifrado.Tamanho("justificativa_cifrada"));
    }

    [Theory]
    [InlineData(typeof(ParecerDaBanca), "pareceres_da_banca", 13)]
    [InlineData(typeof(ItemDoParecer), "itens_do_parecer", 6)]
    [InlineData(typeof(DevolucaoDaAvaliacao), "devolucoes_da_avaliacao", 8)]
    public void Tabelas_DescrevemTodasAsColunas(Type entidade, string tabela, int colunas) =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(entidade, tabela).Should().HaveCount(colunas);
}
