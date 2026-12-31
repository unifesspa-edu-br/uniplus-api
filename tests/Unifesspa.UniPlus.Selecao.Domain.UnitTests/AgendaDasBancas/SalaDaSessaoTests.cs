namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class SalaDaSessaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void PorCriar_NovaSala_IniciaSemProgresso()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.Situacao.Should().Be(SituacaoDaSala.PorCriar);
        (sala.EventoId, sala.SalaId, sala.Tentativas, sala.ProximaTentativaEm).Should().Be((null, null, 0, null));
        sala.RestricaoConfirmada.Should().BeFalse();
        sala.GravacaoConfirmada.Should().BeFalse();
    }

    [Fact]
    public void ReservarEvento_ComIdentificadorAnterior_PreservaOPrimeiro()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento").Should().BeTrue();
        sala.ReservarEvento("outro").Should().BeTrue();
        sala.EventoId.Should().Be("evento");
        sala.EventoCriado().Should().BeTrue();
        sala.Situacao.Should().Be(SituacaoDaSala.AguardandoConferencia);
    }

    [Fact]
    public void EventoCriado_SemReserva_NaoAlteraSala()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.EventoCriado().Should().BeFalse();
        sala.Situacao.Should().Be(SituacaoDaSala.PorCriar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegistrarConfiguracao_LeiturasParciaisNaoSeSomam_ConcluiQuandoAmbasConfirmadas(bool restricaoPrimeiro)
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Configurando);
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.RegistrarConfiguracao(restricaoPrimeiro, !restricaoPrimeiro).Should().BeTrue();
        (sala.RestricaoConfirmada, sala.GravacaoConfirmada).Should().Be((restricaoPrimeiro, !restricaoPrimeiro));
        sala.Situacao.Should().Be(SituacaoDaSala.Configurando);
        sala.RegistrarConfiguracao(!restricaoPrimeiro, restricaoPrimeiro).Should().BeTrue();
        (sala.Situacao, sala.RestricaoConfirmada, sala.GravacaoConfirmada)
            .Should().Be((SituacaoDaSala.Configurando, !restricaoPrimeiro, restricaoPrimeiro));
        sala.RegistrarConfiguracao(true, true).Should().BeTrue();
        (sala.Situacao, sala.Tentativas, sala.ProximaTentativaEm).Should().Be((SituacaoDaSala.Pronta, 0, null));
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 30)]
    [InlineData(3, 60)]
    [InlineData(4, 300)]
    [InlineData(5, 900)]
    public void FalhaTemporaria_CincoPrimeiras_AgendaIntervalo(int tentativa, int segundos)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        for (int i = 0; i < tentativa; i++)
            sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.Tentativas.Should().Be(tentativa);
        sala.ProximaTentativaEm.Should().Be(Agora.AddSeconds(segundos));
        sala.Situacao.Should().Be(SituacaoDaSala.PorCriar);
    }

    [Fact]
    public void FalhaTemporaria_SextaTentativa_EncerraCriacao()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        for (int i = 0; i < 6; i++)
            sala.FalhaTemporaria(Agora).Should().BeTrue();
        (sala.Situacao, sala.Tentativas, sala.ProximaTentativaEm).Should().Be((SituacaoDaSala.NaoCriada, 6, null));
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.AguardandoConferencia)]
    [InlineData(SituacaoDaSala.Configurando)]
    public void FalhaDefinitiva_CriacaoPendente_MarcaNaoCriada(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = NaSituacao(situacao);
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.FalhaDefinitiva(Agora).Should().BeTrue();
        sala.Situacao.Should().Be(SituacaoDaSala.NaoCriada);
        sala.ProximaTentativaEm.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reconfigurar_NaoCriada_RetomaConformeSalaDisponivel(bool comSala)
    {
        SalaDaSessao sala = NaSituacao(comSala ? SituacaoDaSala.Configurando : SituacaoDaSala.AguardandoConferencia);
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.FalhaDefinitiva(Agora).Should().BeTrue();
        sala.Reconfigurar().Should().BeTrue();
        sala.Situacao.Should().Be(comSala ? SituacaoDaSala.Configurando : SituacaoDaSala.PorCriar);
        (sala.EventoId, sala.Tentativas, sala.ProximaTentativaEm).Should().Be(("evento", 0, null));
    }

    [Fact]
    public void Reconfigurar_SalaPronta_PreservaRestricaoEExigeConferenciaDaGravacao()
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Pronta);
        sala.Reconfigurar().Should().BeTrue();
        (sala.Situacao, sala.RestricaoConfirmada, sala.GravacaoConfirmada)
            .Should().Be((SituacaoDaSala.Configurando, true, false));
    }

    [Fact]
    public void Reconfigurar_Configurando_ReiniciaTentativasEConfirmacaoDaGravacao()
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Configurando);
        sala.RegistrarConfiguracao(false, true).Should().BeTrue();
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.Reconfigurar().Should().BeTrue();
        (sala.Situacao, sala.GravacaoConfirmada, sala.Tentativas, sala.ProximaTentativaEm)
            .Should().Be((SituacaoDaSala.Configurando, false, 0, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reconfigurar_Cancelamento_RetomaCriacaoConformeEventoFoiApagado(bool confirmado)
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Pronta);
        sala.Cancelar().Should().BeTrue();
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        if (confirmado) sala.CancelamentoConfirmado().Should().BeTrue();
        sala.Reconfigurar().Should().BeTrue();
        (sala.Situacao, sala.EventoId, sala.SalaId).Should().Be((SituacaoDaSala.PorCriar, confirmado ? null : "evento", null));
        (sala.RestricaoConfirmada, sala.GravacaoConfirmada, sala.Tentativas, sala.ProximaTentativaEm)
            .Should().Be((false, false, 0, null));
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.AguardandoConferencia)]
    [InlineData(SituacaoDaSala.Configurando)]
    public void EventoAusente_EventoReservado_ReiniciaProgressoSemReiniciarTentativas(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = NaSituacao(situacao);
        if (situacao == SituacaoDaSala.PorCriar) sala.ReservarEvento("evento").Should().BeTrue();
        if (situacao == SituacaoDaSala.Configurando) sala.RegistrarConfiguracao(true, false).Should().BeTrue();
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.EventoAusente().Should().BeTrue();
        (sala.Situacao, sala.EventoId, sala.SalaId).Should().Be((SituacaoDaSala.PorCriar, null, null));
        (sala.RestricaoConfirmada, sala.GravacaoConfirmada, sala.Tentativas, sala.ProximaTentativaEm)
            .Should().Be((false, false, 1, Agora.AddSeconds(10)));
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.Pronta)]
    [InlineData(SituacaoDaSala.NaoCriada)]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.Cancelada)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public void EventoAusente_SituacaoNaoAdmitida_NaoAlteraDados(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = NaSituacao(situacao);
        (SituacaoDaSala, string?, string?, bool, bool, int, DateTimeOffset?) antes = Dados(sala);
        sala.EventoAusente().Should().BeFalse();
        Dados(sala).Should().Be(antes);
    }

    [Fact]
    public void EventoAusente_RepeticoesMantidas_EncerraCriacaoNoLimite()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        for (int i = 0; i < 5; i++) sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.ReservarEvento("evento").Should().BeTrue();
        sala.EventoAusente().Should().BeTrue();
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        (sala.Situacao, sala.Tentativas, sala.ProximaTentativaEm).Should().Be((SituacaoDaSala.NaoCriada, 6, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LimpezaIniciada_AposFalha_ZeraTentativasEEspera(bool informarLink)
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Configurando);
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        if (informarLink) sala.InformarLink();
        else sala.Cancelar().Should().BeTrue();
        (sala.Tentativas, sala.ProximaTentativaEm).Should().Be((0, null));
        sala.FalhaTemporaria(Agora).Should().BeTrue();
        (sala.Tentativas, sala.ProximaTentativaEm).Should().Be((1, Agora.AddSeconds(10)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FalhaDefinitiva_LimpezaSemTentativaAnterior_AgendaUltimoIntervalo(bool informarLink)
    {
        SalaDaSessao sala = NaSituacao(informarLink ? SituacaoDaSala.LinkInformado : SituacaoDaSala.PorCancelar);
        sala.FalhaDefinitiva(Agora).Should().BeTrue();
        (sala.Tentativas, sala.ProximaTentativaEm).Should().Be((0, Agora.AddMinutes(15)));
    }

    [Fact]
    public void FalhaDefinitiva_LinkSemEvento_NaoAlteraDados()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.InformarLink();
        sala.FalhaDefinitiva(Agora).Should().BeFalse();
        (sala.Situacao, sala.Tentativas, sala.ProximaTentativaEm).Should().Be((SituacaoDaSala.LinkInformado, 0, null));
    }

    [Fact]
    public void Cancelar_SemEvento_CancelaImediatamente()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.Cancelar().Should().BeTrue();
        sala.Situacao.Should().Be(SituacaoDaSala.Cancelada);
    }

    [Fact]
    public void CancelamentoConfirmado_ComEvento_ConcluiCancelamento()
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.PorCancelar);
        sala.CancelamentoConfirmado().Should().BeTrue();
        sala.Situacao.Should().Be(SituacaoDaSala.Cancelada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Falhas_LimpezaPendente_NaoDesistem(bool linkInformado)
    {
        SalaDaSessao sala = NaSituacao(linkInformado ? SituacaoDaSala.LinkInformado : SituacaoDaSala.PorCancelar);
        for (int i = 0; i < 8; i++)
            sala.FalhaTemporaria(Agora).Should().BeTrue();
        sala.FalhaDefinitiva(Agora.AddMinutes(1)).Should().BeTrue();
        sala.Situacao.Should().Be(linkInformado ? SituacaoDaSala.LinkInformado : SituacaoDaSala.PorCancelar);
        sala.ProximaTentativaEm.Should().Be(Agora.AddMinutes(16));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InformarLink_ComOuSemEvento_IndicaLimpeza(bool comEvento)
    {
        SalaDaSessao sala = comEvento ? NaSituacao(SituacaoDaSala.Configurando) : SalaDaSessao.PorCriar();
        sala.InformarLink();
        sala.TemEventoALimpar.Should().Be(comEvento);
        sala.CancelamentoConfirmado().Should().Be(comEvento);
        (sala.Situacao, sala.EventoId, sala.SalaId).Should().Be((SituacaoDaSala.LinkInformado, null, null));
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar, false)]
    [InlineData(SituacaoDaSala.AguardandoConferencia, false)]
    [InlineData(SituacaoDaSala.Configurando, false)]
    [InlineData(SituacaoDaSala.Pronta, false)]
    [InlineData(SituacaoDaSala.NaoCriada, true)]
    [InlineData(SituacaoDaSala.PorCancelar, false)]
    [InlineData(SituacaoDaSala.Cancelada, false)]
    [InlineData(SituacaoDaSala.LinkInformado, true)]
    public void AceitaLinkInformado_ConformeIntegracaoESituacao_IndicaElegibilidade(SituacaoDaSala situacao, bool esperado)
    {
        SalaDaSessao sala = NaSituacao(situacao);
        sala.AceitaLinkInformado(true).Should().Be(esperado);
        sala.AceitaLinkInformado(false).Should().BeTrue();
    }

    [Fact]
    public void ToString_ComIdentificadores_MostraSomenteTipoESituacao()
    {
        SalaDaSessao sala = NaSituacao(SituacaoDaSala.Configurando);
        sala.ToString().Should().Be("SalaDaSessao: Configurando");
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.AguardandoConferencia)]
    [InlineData(SituacaoDaSala.Configurando)]
    [InlineData(SituacaoDaSala.Pronta)]
    [InlineData(SituacaoDaSala.NaoCriada)]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.Cancelada)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public void Transicoes_SituacaoNaoAdmitida_NaoAlteramDados(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = NaSituacao(situacao);
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConvites(false).Should().BeTrue();
        (SituacaoDaSala, string?, string?, bool, bool, int, DateTimeOffset?) antes = Dados(sala);
        if (situacao != SituacaoDaSala.PorCriar) sala.ReservarEvento("outro").Should().BeFalse();
        if (situacao != SituacaoDaSala.PorCriar) sala.EventoCriado().Should().BeFalse();
        if (situacao != SituacaoDaSala.AguardandoConferencia) sala.ConferenciaDisponivel("outra").Should().BeFalse();
        if (situacao != SituacaoDaSala.Configurando) sala.RegistrarConfiguracao(true, true).Should().BeFalse();
        if (situacao is SituacaoDaSala.PorCriar or SituacaoDaSala.AguardandoConferencia or SituacaoDaSala.LinkInformado) sala.Reconfigurar().Should().BeFalse();
        if (situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada or SituacaoDaSala.LinkInformado) sala.Cancelar().Should().BeFalse();
        if (situacao is not (SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado)) sala.CancelamentoConfirmado().Should().BeFalse();
        if (situacao is SituacaoDaSala.Pronta or SituacaoDaSala.NaoCriada or SituacaoDaSala.Cancelada) sala.FalhaTemporaria(Agora).Should().BeFalse();
        if (situacao is SituacaoDaSala.Pronta or SituacaoDaSala.NaoCriada or SituacaoDaSala.Cancelada) sala.FalhaDefinitiva(Agora).Should().BeFalse();
        Dados(sala).Should().Be(antes);
    }

    private static (SituacaoDaSala, string?, string?, bool, bool, int, DateTimeOffset?) Dados(SalaDaSessao sala) =>
        (sala.Situacao, sala.EventoId, sala.SalaId, sala.RestricaoConfirmada, sala.GravacaoConfirmada, sala.Tentativas, sala.ProximaTentativaEm);

    private static SalaDaSessao NaSituacao(SituacaoDaSala situacao)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        if (situacao == SituacaoDaSala.PorCriar) return sala;
        sala.ReservarEvento("evento").Should().BeTrue();
        if (situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada)
        {
            sala.Cancelar().Should().BeTrue();
            if (situacao == SituacaoDaSala.Cancelada) sala.CancelamentoConfirmado().Should().BeTrue();
            return sala;
        }
        sala.EventoCriado().Should().BeTrue();
        if (situacao == SituacaoDaSala.AguardandoConferencia) return sala;
        sala.ConferenciaDisponivel("sala").Should().BeTrue();
        PrepararConfiguracao(sala, situacao);
        return sala;
    }

    private static void PrepararConfiguracao(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        if (situacao == SituacaoDaSala.NaoCriada) sala.FalhaDefinitiva(Agora).Should().BeTrue();
        if (situacao == SituacaoDaSala.LinkInformado) sala.InformarLink();
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true).Should().BeTrue();
    }
}
