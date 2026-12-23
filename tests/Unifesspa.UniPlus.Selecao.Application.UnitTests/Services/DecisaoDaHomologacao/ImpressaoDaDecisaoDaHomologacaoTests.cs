namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;

public sealed class ImpressaoDaDecisaoDaHomologacaoTests
{
    [Fact(DisplayName = "A impressão do comando da decisão não leva o texto complementar")]
    public void ToString_DoComando_NaoLevaOTexto()
    {
        const string texto = "Fundamentação fictícia reservada";
        DecidirHomologacaoDasInscricoesCommand comando = new(Guid.CreateVersion7(), null!, "INDEFERIDA", Guid.CreateVersion7(), [], texto);

        comando.ToString().Should().NotContain(texto);
    }
}
