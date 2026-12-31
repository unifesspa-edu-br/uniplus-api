namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class ConvitesDaSalaTests
{
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch;

    [Fact]
    public void PorCriar_NovaSala_ConvitesPorEnviar() =>
        SalaDaSessao.PorCriar().Convites.Should().Be(SituacaoDosConvites.PorEnviar);

    [Theory]
    [InlineData(false, SituacaoDosConvites.Enviados)]
    [InlineData(true, SituacaoDosConvites.EnviadosSemTodaABanca)]
    public void RegistrarConvites_SalaPronta_RegistraEZeraTentativas(bool faltaEmail, SituacaoDosConvites esperado)
    {
        SalaDaSessao sala = Pronta();
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.RegistrarConvites(faltaEmail).Should().BeTrue();
        sala.Convites.Should().Be(esperado);
        sala.Tentativas.Should().Be(0);
        sala.ProximaTentativaEm.Should().BeNull();
        sala.TemTrabalhoPendente.Should().BeFalse();
        sala.RegistrarConvites(false).Should().BeFalse();
    }

    [Fact]
    public void RegistrarConvites_SalaNaoPronta_Recusa() =>
        SalaDaSessao.PorCriar().RegistrarConvites(false).Should().BeFalse();

    [Fact]
    public void FalhaTemporaria_Convites_ContinuaTentandoNoMaiorIntervalo()
    {
        SalaDaSessao sala = Pronta();
        TimeSpan[] intervalos = [TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
        foreach (TimeSpan intervalo in intervalos)
        {
            sala.FalhaTemporaria(Agora).Should().BeTrue();
            sala.ProximaTentativaEm.Should().Be(Agora + intervalo);
        }
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        (sala.Situacao, sala.Convites, sala.Tentativas).Should().Be((SituacaoDaSala.Pronta, SituacaoDosConvites.PorEnviar, 6));
        sala.ProximaTentativaEm.Should().Be(Agora.AddMinutes(15));
        sala.RegistrarConvites(false).Should().BeTrue();
        sala.Convites.Should().Be(SituacaoDosConvites.Enviados);
        sala.ProximaTentativaEm.Should().BeNull();
    }

    [Fact]
    public void FalhaDefinitiva_Convites_MantemSalaPronta()
    {
        SalaDaSessao sala = Pronta();
        sala.FalhaDefinitiva(Agora).Should().BeTrue();
        (sala.Situacao, sala.Convites).Should().Be((SituacaoDaSala.Pronta, SituacaoDosConvites.NaoEnviados));
        sala.FalhaDefinitiva(Agora).Should().BeFalse();
    }

    [Fact]
    public void PedirConvites_AposFalhaDefinitiva_RetomaEnvio()
    {
        SalaDaSessao sala = Pronta();
        sala.FalhaDefinitiva(Agora);
        sala.PedirConvites().Should().BeTrue();
        sala.Convites.Should().Be(SituacaoDosConvites.PorEnviar);
        sala.TemTrabalhoPendente.Should().BeTrue();
    }

    [Fact]
    public void PedirConvites_SalaPronta_RetomaEZeraTentativas()
    {
        SalaDaSessao sala = Pronta();
        sala.FalhaTemporaria(Agora);
        sala.PedirConvites().Should().BeTrue();
        (sala.Situacao, sala.Convites, sala.Tentativas).Should().Be((SituacaoDaSala.Pronta, SituacaoDosConvites.PorEnviar, 0));
        sala.ProximaTentativaEm.Should().BeNull();
        sala.TemTrabalhoPendente.Should().BeTrue();
    }

    [Fact]
    public void PedirConvites_SalaEmCriacao_PreservaTentativas()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.FalhaTemporaria(Agora);
        sala.PedirConvites().Should().BeTrue();
        sala.Tentativas.Should().Be(1);
        sala.ProximaTentativaEm.Should().Be(Agora.AddSeconds(10));
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.Cancelada)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public void PedirConvites_SalaIndisponivel_NaoReabre(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        if (situacao == SituacaoDaSala.PorCancelar) sala.ReservarEvento("evento");
        if (situacao == SituacaoDaSala.LinkInformado) sala.InformarLink();
        else sala.Cancelar();
        sala.PedirConvites().Should().BeFalse();
        sala.Situacao.Should().Be(situacao);
    }

    [Fact]
    public void Reconfigurar_ConvitesEnviados_VoltaAPedir()
    {
        SalaDaSessao sala = Pronta();
        sala.RegistrarConvites(false);
        sala.Reconfigurar().Should().BeTrue();
        sala.Convites.Should().Be(SituacaoDosConvites.PorEnviar);
        sala.EventoAusente().Should().BeTrue();
        sala.Convites.Should().Be(SituacaoDosConvites.PorEnviar);
    }

    [Fact]
    public void PedirConvites_DuasSalas_IncrementaRevisaoUmaVez()
    {
        SalasDaSessao salas = SalasDaSessao.PorCriar();
        salas.PedirConvites().Should().BeTrue();
        salas.Revisao.Should().Be(2);
        salas.Entrevista.InformarLink();
        salas.Discussao.Cancelar();
        salas.PedirConvites().Should().BeFalse();
        salas.Revisao.Should().Be(2);
    }

    private static SalaDaSessao Pronta()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento").Should().BeTrue();
        sala.EventoCriado().Should().BeTrue();
        sala.ConferenciaDisponivel("sala").Should().BeTrue();
        sala.RegistrarConfiguracao(true, true).Should().BeTrue();
        return sala;
    }
}
