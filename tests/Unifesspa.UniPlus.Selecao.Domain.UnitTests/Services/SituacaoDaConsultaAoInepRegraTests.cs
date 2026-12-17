namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class SituacaoDaConsultaAoInepRegraTests
{
    [Theory]
    [InlineData(0, 0, 1, 2, 2, SituacaoDaConsultaAoInep.NaoExigida)]
    [InlineData(1, 0, null, 0, 0, SituacaoDaConsultaAoInep.PorFazer)]
    [InlineData(1, 0, -1, 2, 2, SituacaoDaConsultaAoInep.PorFazer)]
    [InlineData(1, 0, 0, 2, 2, SituacaoDaConsultaAoInep.PorFazer)]
    [InlineData(1, 0, 1, 2, 2, SituacaoDaConsultaAoInep.Concluida)]
    [InlineData(1, 0, 1, 0, 0, SituacaoDaConsultaAoInep.PorFazer)]
    [InlineData(1, null, 1, 2, 2, SituacaoDaConsultaAoInep.PorFazer)]
    [InlineData(1, 0, 1, 3, 0, SituacaoDaConsultaAoInep.RetornoAguardado)]
    [InlineData(1, 0, 1, 3, 2, SituacaoDaConsultaAoInep.RetornoAguardado)]
    [InlineData(1, 0, 1, 3, 3, SituacaoDaConsultaAoInep.Concluida)]
    [InlineData(1, 2, 1, 3, 3, SituacaoDaConsultaAoInep.PorFazer)]
    public void Calcular_CenariosDaConsulta_DevolveSituacao(int inscricoes, int? encerramento, int? envio,
        int partes, int recebidas, SituacaoDaConsultaAoInep esperada)
    {
        DateTimeOffset? fim = encerramento is null ? null : DateTimeOffset.UnixEpoch.AddTicks(encerramento.Value);
        DateTimeOffset? gerado = envio is null ? null : DateTimeOffset.UnixEpoch.AddTicks(envio.Value);
        SituacaoDaConsultaAoInepRegra.Calcular(inscricoes, fim is not null && gerado is not null
            && new JanelaDaInscricao(fim.Value, fim.Value).Encerrou(gerado.Value), partes, recebidas).Should().Be(esperada);
    }
}
