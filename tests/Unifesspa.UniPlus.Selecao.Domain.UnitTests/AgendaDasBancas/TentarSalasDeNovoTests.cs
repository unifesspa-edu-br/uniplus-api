namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class TentarSalasDeNovoTests
{
    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.AguardandoConferencia)]
    [InlineData(SituacaoDaSala.Configurando)]
    [InlineData(SituacaoDaSala.Pronta)]
    [InlineData(SituacaoDaSala.NaoCriada)]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.Cancelada)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public void TentarDeNovo_CadaSituacao_SoRetomaNaoCriada(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        Preparar(sala, situacao);
        bool esperada = situacao == SituacaoDaSala.NaoCriada;
        sala.PodeTentarDeNovo.Should().Be(esperada);
        sala.TentarDeNovo().Should().Be(esperada);
        sala.Situacao.Should().Be(esperada ? SituacaoDaSala.PorCriar : situacao);
    }

    [Theory]
    [InlineData(SituacaoDosConvites.PorEnviar, false)]
    [InlineData(SituacaoDosConvites.Enviados, false)]
    [InlineData(SituacaoDosConvites.NaoEnviados, true)]
    [InlineData(SituacaoDosConvites.EnviadosSemTodaABanca, true)]
    public void TentarDeNovo_CadaSituacaoDosConvites_SoRetomaFalhosOuIncompletos(SituacaoDosConvites convites, bool esperada)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        Preparar(sala, SituacaoDaSala.Pronta);
        if (convites == SituacaoDosConvites.NaoEnviados) sala.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        if (convites is SituacaoDosConvites.Enviados or SituacaoDosConvites.EnviadosSemTodaABanca)
            sala.RegistrarConvites(convites == SituacaoDosConvites.EnviadosSemTodaABanca);
        sala.PodeTentarDeNovo.Should().Be(esperada);
        sala.TentarDeNovo().Should().Be(esperada);
        sala.Convites.Should().Be(esperada ? SituacaoDosConvites.PorEnviar : convites);
    }

    [Fact]
    public void TentarDeNovo_SalasEmSituacoesDiferentes_AlteraSomenteNecessariasEIncrementaUmaVez()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        Preparar(salas.Entrevista, SituacaoDaSala.NaoCriada);
        Preparar(salas.Discussao, SituacaoDaSala.Pronta);
        salas.Discussao.RegistrarConvites(false);
        salas.PodeTentarDeNovo.Should().BeTrue();
        salas.TentarDeNovo().Should().BeTrue();
        (salas.Revisao, salas.Entrevista.Situacao, salas.Discussao.Convites)
            .Should().Be((2, SituacaoDaSala.PorCriar, SituacaoDosConvites.Enviados));
        salas.PodeTentarDeNovo.Should().BeFalse();
        salas.TentarDeNovo().Should().BeFalse();
        salas.Revisao.Should().Be(2);
    }

    [Fact]
    public void TentarDeNovo_DuasSalasPendentes_IncrementaUmaVez()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        Preparar(salas.Entrevista, SituacaoDaSala.NaoCriada);
        Preparar(salas.Discussao, SituacaoDaSala.Pronta);
        salas.Discussao.RegistrarConvites(true);
        salas.TentarDeNovo().Should().BeTrue();
        (salas.Revisao, salas.Entrevista.Situacao, salas.Discussao.Convites)
            .Should().Be((2, SituacaoDaSala.PorCriar, SituacaoDosConvites.PorEnviar));
    }

    private static void Preparar(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        if (situacao == SituacaoDaSala.PorCriar) return;
        if (situacao == SituacaoDaSala.LinkInformado) { sala.InformarLink(); return; }
        if (situacao == SituacaoDaSala.NaoCriada) { sala.FalhaDefinitiva(DateTimeOffset.UnixEpoch); return; }
        sala.ReservarEvento("evento");
        if (situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada)
        {
            sala.Cancelar();
            if (situacao == SituacaoDaSala.Cancelada) sala.CancelamentoConfirmado();
            return;
        }
        sala.EventoCriado();
        if (situacao == SituacaoDaSala.AguardandoConferencia) return;
        sala.ConferenciaDisponivel("sala");
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true);
    }
}
