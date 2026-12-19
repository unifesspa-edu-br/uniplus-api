namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;

public sealed class TipoFaseCatalogoTests
{
    [Fact(DisplayName = "Constante da solicitação de isenção pertence ao vocabulário")]
    public void Catalogo_CodigoSolicitacaoIsencao_EhDoVocabulario()
    {
        TipoFaseCatalogo.Codigos.Should().Contain(TipoFaseCatalogo.CodigoSolicitacaoIsencao);
        TipoFaseCatalogo.EhDoVocabulario(TipoFaseCatalogo.CodigoSolicitacaoIsencao).Should().BeTrue();
    }

    [Fact(DisplayName = "A importação das notas do INEP pertence ao vocabulário")]
    public void Catalogo_ImportacaoNotasInep_PertenceAoVocabulario() =>
        TipoFaseCatalogo.EhDoVocabulario("IMPORTACAO_NOTAS_INEP").Should().BeTrue();

    [Theory(DisplayName = "Só a fase de avaliação admite agrupar Etapas")]
    [InlineData("IMPORTACAO_NOTAS_INEP", false)]
    [InlineData("AVALIACAO", true)]
    [InlineData("INSCRICAO", false)]
    [InlineData("HOMOLOGACAO_INSCRICOES", false)]
    [InlineData("HABILITACAO", false)]
    [InlineData("avaliacao", false)]
    [InlineData("FASE_FORA_DO_CATALOGO", false)]
    [InlineData(null, false)]
    public void AdmiteAgruparEtapas_SoNaAvaliacao(string? codigo, bool esperado) =>
        TipoFaseCatalogo.AdmiteAgruparEtapas(codigo).Should().Be(esperado);

}
