namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComparacaoDeTextoSensivelTests
{
    [Theory]
    [InlineData(" texto ", "texto", true)]
    [InlineData("Texto", "texto", false)]
    public void MesmoTexto_Conteudos_RetornaIgualdade(string primeiro, string segundo, bool esperado) =>
        TextoSensivel.Criar(primeiro).MesmoTexto(TextoSensivel.Criar(segundo)).Should().Be(esperado);

    [Fact]
    public void ToString_DecisaoVigente_NaoRevelaDados()
    {
        DecisaoVigenteDaInscricao decisao = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, Guid.NewGuid(), TextoSensivelCifrado.Reidratar([1]), default);
        decisao.ToString().Should().Be(nameof(DecisaoVigenteDaInscricao));
    }
}
