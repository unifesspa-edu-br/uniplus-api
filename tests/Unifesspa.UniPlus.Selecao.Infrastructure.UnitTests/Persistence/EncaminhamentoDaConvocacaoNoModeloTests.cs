namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class EncaminhamentoDaConvocacaoNoModeloTests
{
    [Fact]
    public void Encaminhamento_TemUmaBancaPorConvocacao()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("encaminhamentos_da_convocacao", "ux_encaminhamentos_da_convocacao_convocacao_banca");

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("convocacao_id", "banca_id");
    }

    [Theory]
    [InlineData("fk_encaminhamentos_da_convocacao_versao", nameof(EncaminhamentoDaConvocacao.VersaoConfiguracaoId), nameof(EncaminhamentoDaConvocacao.ProcessoSeletivoId))]
    [InlineData("fk_encaminhamentos_da_convocacao_banca", nameof(EncaminhamentoDaConvocacao.BancaId), nameof(EncaminhamentoDaConvocacao.ProcessoSeletivoId))]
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
            .BeEquivalentTo("id", "encaminhamento_id", "designacao_id", "atribuicao_vigente_id", "parecer_vigente_id", "xmin");
        ModeloDaSelecao.Indice("avaliacoes_da_convocacao", "ux_avaliacoes_da_convocacao_encaminhamento").Unico.Should().BeTrue();
        ModeloDaSelecao.PropriedadeDaColuna("avaliacoes_da_convocacao", "xmin").IsConcurrencyToken.Should().BeTrue();
    }
}
