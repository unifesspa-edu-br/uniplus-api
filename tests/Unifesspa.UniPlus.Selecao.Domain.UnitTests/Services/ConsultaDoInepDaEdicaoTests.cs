namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConsultaDoInepDaEdicaoTests
{
    [Theory]
    [InlineData(1, true, null, 0, SituacaoDaConsultaAoInep.PorFazer, false)]
    [InlineData(1, true, -1, 2, SituacaoDaConsultaAoInep.PorFazer, false)]
    [InlineData(1, true, 0, 2, SituacaoDaConsultaAoInep.PorFazer, false)]
    [InlineData(1, true, 1, 1, SituacaoDaConsultaAoInep.RetornoAguardado, true)]
    [InlineData(1, true, 1, 2, SituacaoDaConsultaAoInep.Concluida, true)]
    [InlineData(1, false, 1, 2, SituacaoDaConsultaAoInep.PorFazer, false)]
    [InlineData(0, true, 1, 2, SituacaoDaConsultaAoInep.NaoExigida, true)]
    public void Situar_CondicoesDaEdicao_DevolveSituacaoEInformacaoDoEnvio(
        int inscricoes, bool temPeriodo, int? instanteDoEnvio, int partesRecebidas,
        SituacaoDaConsultaAoInep situacaoEsperada, bool depoisDoEncerramento)
    {
        DateTimeOffset fim = DateTimeOffset.UnixEpoch;
        JanelaDaInscricao? periodo = temPeriodo ? new(fim.AddDays(-1), fim) : null;
        ResumoDoUltimoEnvio? envio = instanteDoEnvio is null ? null :
            new(Guid.Empty, fim.AddTicks(instanteDoEnvio.Value), 1, 2);
        ResumoDaEdicaoDoEnem resumo = new("2024", inscricoes, envio, partesRecebidas, 0, 0);

        SituacaoDaConsultaDaEdicao resultado = ConsultaDoInepDaEdicao.Situar(resumo, periodo);

        resultado.Situacao.Should().Be(situacaoEsperada);
        resultado.UltimoEnvioDepoisDoEncerramento.Should().Be(depoisDoEncerramento);
    }
}
