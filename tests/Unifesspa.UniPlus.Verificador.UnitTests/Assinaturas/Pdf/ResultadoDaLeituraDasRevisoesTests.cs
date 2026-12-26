namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

public sealed class ResultadoDaLeituraDasRevisoesTests
{
    [Fact(DisplayName = "A recusa sem a posição de uma revisão não pode ser criada")]
    public void RecusadaSemPosicao_Lanca() =>
        FluentActions.Invoking(static () => ResultadoDaLeituraDasRevisoes.Recusada(RecusaDaRevisao.FormatoNaoReconhecido, 0))
            .Should().Throw<ArgumentOutOfRangeException>();
}
