namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class EncaminhamentoDaConvocacaoNoModeloTests
{
    [Fact]
    public void Encaminhamento_TemUmaBancaPorConvocacaoEAnalise()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("encaminhamentos_da_convocacao", "ux_encaminhamentos_da_convocacao_convocacao_analise");

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("convocacao_id", "primeira_banca_da_analise_id");
        ModeloDaSelecao.Colunas("encaminhamentos_da_convocacao").Single(c => c.Nome == "primeira_banca_da_analise_id").Anulavel.Should().BeFalse();
    }

    [Fact]
    public void Encaminhamento_AceitaQuemIndicouABancaVazio()
    {
        ColunaDoModelo coluna = ModeloDaSelecao.Colunas("encaminhamentos_da_convocacao").Single(c => c.Nome == "encaminhada_por");

        coluna.Anulavel.Should().BeTrue();
    }

    [Fact]
    public void Encaminhamento_GuardaONumeroDaChamadaAPartirDeUm()
    {
        ModeloDaSelecao.Colunas("encaminhamentos_da_convocacao").Single(c => c.Nome == "numero_da_chamada").Anulavel.Should().BeFalse();
        ModeloDaSelecao.SqlDaRestricao(typeof(EncaminhamentoDaConvocacao), "ck_encaminhamentos_da_convocacao_numero_da_chamada")
            .Should().Be("numero_da_chamada >= 1");
    }

    [Theory]
    [InlineData("fk_encaminhamentos_da_convocacao_versao", nameof(EncaminhamentoDaConvocacao.VersaoConfiguracaoId), nameof(EncaminhamentoDaConvocacao.ProcessoSeletivoId))]
    [InlineData("fk_encaminhamentos_da_convocacao_banca", nameof(EncaminhamentoDaConvocacao.BancaId), nameof(EncaminhamentoDaConvocacao.ProcessoSeletivoId))]
    [InlineData("fk_encaminhamentos_da_convocacao_primeira_banca", nameof(EncaminhamentoDaConvocacao.PrimeiraBancaDaAnaliseId), nameof(EncaminhamentoDaConvocacao.ProcessoSeletivoId))]
    [InlineData("fk_encaminhamentos_da_convocacao_inscricao", nameof(EncaminhamentoDaConvocacao.InscricaoId))]
    public void Encaminhamento_VinculaCadaReferenciaDaSelecao(string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(EncaminhamentoDaConvocacao)).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void Avaliacao_TemOEncaminhamentoQuemAvaliaEOControleDeConcorrencia()
    {
        ModeloDaSelecao.Colunas("avaliacoes_da_convocacao").Select(c => c.Nome).Should()
            .BeEquivalentTo("id", "encaminhamento_id", "designacao_id", "atribuicao_vigente_id", "parecer_vigente_id",
                "situacao_da_pre_analise", "xmin");
        ModeloDaSelecao.Indice("avaliacoes_da_convocacao", "ux_avaliacoes_da_convocacao_encaminhamento").Unico.Should().BeTrue();
        ModeloDaSelecao.PropriedadeDaColuna("avaliacoes_da_convocacao", "xmin").IsConcurrencyToken.Should().BeTrue();
    }
}
