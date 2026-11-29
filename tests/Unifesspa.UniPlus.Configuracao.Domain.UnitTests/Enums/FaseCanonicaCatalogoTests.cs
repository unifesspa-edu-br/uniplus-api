namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;

public sealed class FaseCanonicaCatalogoTests
{
    [Fact(DisplayName = "Constante da solicitação de isenção pertence ao rol canônico")]
    public void Catalogo_CodigoSolicitacaoIsencao_EhCanonico()
    {
        FaseCanonicaCatalogo.Codigos.Should().Contain(FaseCanonicaCatalogo.CodigoSolicitacaoIsencao);
        FaseCanonicaCatalogo.EhCanonico(FaseCanonicaCatalogo.CodigoSolicitacaoIsencao).Should().BeTrue();
    }

    [Theory(DisplayName = "Só a fase de avaliação admite agrupar Etapas")]
    [InlineData("AVALIACAO", true)]
    [InlineData("INSCRICAO", false)]
    [InlineData("HOMOLOGACAO_INSCRICOES", false)]
    [InlineData("HABILITACAO", false)]
    [InlineData("avaliacao", false)]
    [InlineData("FASE_FORA_DO_CATALOGO", false)]
    [InlineData(null, false)]
    public void AdmiteAgruparEtapas_SoNaAvaliacao(string? codigo, bool esperado) =>
        FaseCanonicaCatalogo.AdmiteAgruparEtapas(codigo).Should().Be(esperado);

}
