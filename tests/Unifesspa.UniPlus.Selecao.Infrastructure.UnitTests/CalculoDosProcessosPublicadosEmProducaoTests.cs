namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

/// <summary>
/// Confere configurações publicadas contra as regras de nota, eliminação, desempate e acréscimo que o cálculo da classificação conhece, e
/// a recusa de classificar quando a configuração não declara o preenchimento das vagas.
/// </summary>
public sealed class CalculoDosProcessosPublicadosEmProducaoTests
{
    [Theory(DisplayName = "O cálculo conhece todas as regras de nota, eliminação, desempate e acréscimo que o processo publicou")]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void SemCalculo_RegrasPublicadas_NaoFaltaNenhuma(string processo)
    {
        ConfiguracaoPublicada publicada = ConfiguracaoPublicadaEmProducaoDeTeste.Ler(processo);

        RegrasDoCalculoDaClassificacao.SemCalculo(publicada.Avaliacao, publicada.Vagas).Should().BeEmpty();
        publicada.Avaliacao.CriteriosDesempate.Select(static criterio => criterio.Regra.Codigo)
            .Should().Equal("DESEMPATE_MAIOR_NOTA_AREA_ENEM", "DESEMPATE_MAIOR_IDADE");
    }

    [Theory(DisplayName = "A configuração que não declara o preenchimento das vagas não se classifica")]
    [InlineData("psr")]
    [InlineData("medicina")]
    public void Da_SemPreenchimentoDasVagas_NaoSeClassifica(string processo)
    {
        ConfiguracaoPublicada publicada = ConfiguracaoPublicadaEmProducaoDeTeste.Ler(processo);

        Action classificar = () => RegrasDaClassificacaoDoProcesso.Da(publicada.Avaliacao, publicada.Vagas);

        classificar.Should().Throw<InvalidOperationException>().WithMessage("*não declara o preenchimento das vagas*");
    }

    [Theory(DisplayName = "O cálculo conhece as regras de ocupação, de remanejamento e do momento do remanejamento")]
    [InlineData("OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v2")]
    [InlineData("QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA", "v1")]
    [InlineData("REMANEJAMENTO_NA_HORA", "v1")]
    public void Possui_RegraDePreenchimento_Conhece(string codigo, string versao) =>
        OcupacaoDaOferta.Possui(codigo, versao).Should().BeTrue();
}
