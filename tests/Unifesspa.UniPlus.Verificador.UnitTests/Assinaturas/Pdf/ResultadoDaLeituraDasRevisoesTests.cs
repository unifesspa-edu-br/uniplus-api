namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class ResultadoDaLeituraDasRevisoesTests
{
    [Fact(DisplayName = "A recusa leva as revisões anteriores, e a posição dela é a seguinte à última delas")]
    public void Recusada_LevaAsAnteriores()
    {
        IReadOnlyList<RevisaoDoPdf> anteriores = new PdfAssinadoBuilder().ComRevisao().ComRevisao().Ler().Revisoes;

        ResultadoDaLeituraDasRevisoes recusa =
            ResultadoDaLeituraDasRevisoes.Recusada(RecusaDaRevisao.FormatoNaoReconhecido, anteriores, nameof(FormatException));

        recusa.Revisoes.Should().Equal(anteriores);
        recusa.PosicaoDaRecusada.Should().Be(3);
        ResultadoDaLeituraDasRevisoes.Recusada(RecusaDaRevisao.AlteracaoAlemDaAssinatura, []).PosicaoDaRecusada.Should().Be(1);
    }

    [Fact(DisplayName = "Sem recusa, não há posição de revisão recusada")]
    public void Lidas_NaoTemPosicao() => ResultadoDaLeituraDasRevisoes.Lidas([]).PosicaoDaRecusada.Should().BeNull();
}
