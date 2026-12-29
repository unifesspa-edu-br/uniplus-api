namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

public sealed class MotivoDaRemarcacaoRequestTests
{
    private const string Motivo = "Texto sintético de remarcação";

    [Fact]
    public void ToString_AgendarSessao_NaoExibeMotivo()
    {
        var request = new AgendarSessaoDaBancaRequest(null, null, null, null, null, Motivo);

        request.ToString().Should().Be(nameof(AgendarSessaoDaBancaRequest)).And.NotContain(Motivo);
    }

    [Fact]
    public void ToString_AlterarSessao_NaoExibeMotivo()
    {
        var request = new AlterarSessaoDaBancaRequest(null, null, null, Motivo);

        request.ToString().Should().Be(nameof(AlterarSessaoDaBancaRequest)).And.NotContain(Motivo);
    }

    [Fact]
    public void ToString_IncluirParticipantes_NaoExibeMotivo()
    {
        var request = new IncluirParticipantesNaSessaoRequest(null, Motivo);

        request.ToString().Should().Be(nameof(IncluirParticipantesNaSessaoRequest)).And.NotContain(Motivo);
    }
}
