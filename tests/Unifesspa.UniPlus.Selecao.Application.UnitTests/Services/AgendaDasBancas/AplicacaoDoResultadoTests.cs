namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class AplicacaoDoResultadoTests
{
    [Theory]
    [InlineData((int)DesfechoDoTrabalho.Incompleto, SituacaoDaSala.Configurando, 1)]
    [InlineData((int)DesfechoDoTrabalho.FalhaDefinitiva, SituacaoDaSala.NaoCriada, 0)]
    [InlineData((int)DesfechoDoTrabalho.IntegracaoDesligada, SituacaoDaSala.PorCriar, 0)]
    [InlineData((int)DesfechoDoTrabalho.EventoAusente, SituacaoDaSala.PorCriar, 1)]
    public void Aplicar_Desfecho_AtualizaSala(int desfecho, SituacaoDaSala esperado, int tentativas)
    {
        var sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        var resultado = new ResultadoDaSala((DesfechoDoTrabalho)desfecho, true, "sala", "link", false, false);
        AplicacaoDoResultado.Aplicar(sala, SituacaoDaSala.PorCriar, resultado, DateTimeOffset.UnixEpoch);
        Assert.Equal(esperado, sala.Situacao);
        Assert.Equal(tentativas, sala.Tentativas);
    }

    [Fact]
    public void Aplicar_ConfiguracaoConfirmada_TornaSalaPronta()
    {
        var sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        AplicacaoDoResultado.Aplicar(sala, SituacaoDaSala.PorCriar, new(DesfechoDoTrabalho.Concluido, true, "sala", "link", true, true), DateTimeOffset.UnixEpoch);
        Assert.Equal(SituacaoDaSala.Pronta, sala.Situacao);
    }

    [Fact]
    public void Aplicar_CancelamentoConcluido_ConfirmaCancelamento()
    {
        var sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        sala.Cancelar();
        AplicacaoDoResultado.Aplicar(sala, SituacaoDaSala.PorCancelar, new(DesfechoDoTrabalho.Cancelado, false, null, null, false, false), DateTimeOffset.UnixEpoch);
        Assert.Equal(SituacaoDaSala.Cancelada, sala.Situacao);
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar, SituacaoDaSala.PorCancelar, (int)DesfechoDoTrabalho.Concluido)]
    [InlineData(SituacaoDaSala.Configurando, SituacaoDaSala.LinkInformado, (int)DesfechoDoTrabalho.Concluido)]
    [InlineData(SituacaoDaSala.PorCriar, SituacaoDaSala.PorCancelar, (int)DesfechoDoTrabalho.Incompleto)]
    [InlineData(SituacaoDaSala.Configurando, SituacaoDaSala.LinkInformado, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(SituacaoDaSala.PorCancelar, SituacaoDaSala.PorCriar, (int)DesfechoDoTrabalho.Cancelado)]
    [InlineData(SituacaoDaSala.LinkInformado, SituacaoDaSala.PorCriar, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    public void Aplicar_TrabalhoDeOutraSituacao_NaoAlteraSala(SituacaoDaSala inicial, SituacaoDaSala atual, int desfecho)
    {
        var sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        if (atual == SituacaoDaSala.PorCancelar) sala.Cancelar();
        if (atual == SituacaoDaSala.LinkInformado) sala.InformarLink();
        AplicacaoDoResultado.Aplicar(sala, inicial, new((DesfechoDoTrabalho)desfecho, true, "sala", "link", true, true), DateTimeOffset.UnixEpoch);
        Assert.Equal(atual, sala.Situacao);
        Assert.Equal("evento", sala.EventoId);
        Assert.Equal(0, sala.Tentativas);
        Assert.Null(sala.ProximaTentativaEm);
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar)]
    [InlineData(SituacaoDaSala.AguardandoConferencia)]
    [InlineData(SituacaoDaSala.Configurando)]
    [InlineData(SituacaoDaSala.Pronta)]
    public void Aplicar_TrabalhoDeConfiguracaoAposCancelamento_PreservaSala(SituacaoDaSala inicial)
    {
        foreach (SituacaoDaSala atual in new[] { SituacaoDaSala.PorCancelar, SituacaoDaSala.Cancelada, SituacaoDaSala.LinkInformado })
            foreach (DesfechoDoTrabalho desfecho in Enum.GetValues<DesfechoDoTrabalho>())
                ConferirResultadoIgnorado(inicial, atual, desfecho);
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public void Aplicar_TrabalhoDeCancelamentoAposReconfiguracao_PreservaSala(SituacaoDaSala inicial)
    {
        foreach (SituacaoDaSala atual in new[] { SituacaoDaSala.PorCriar, SituacaoDaSala.AguardandoConferencia, SituacaoDaSala.Configurando, SituacaoDaSala.Pronta, SituacaoDaSala.NaoCriada })
            foreach (DesfechoDoTrabalho desfecho in Enum.GetValues<DesfechoDoTrabalho>())
                ConferirResultadoIgnorado(inicial, atual, desfecho);
    }

    private static void ConferirResultadoIgnorado(SituacaoDaSala inicial, SituacaoDaSala atual, DesfechoDoTrabalho desfecho)
    {
        SalaDaSessao sala = CriarSala(atual);
        string? evento = sala.EventoId;
        string? salaId = sala.SalaId;
        AplicacaoDoResultado.Aplicar(sala, inicial, new(desfecho, true, "outra", "link", true, true), DateTimeOffset.UnixEpoch);
        Assert.Equal(atual, sala.Situacao);
        Assert.Equal(evento, sala.EventoId);
        Assert.Equal(salaId, sala.SalaId);
        Assert.Equal(0, sala.Tentativas);
        Assert.Null(sala.ProximaTentativaEm);
    }

    private static SalaDaSessao CriarSala(SituacaoDaSala situacao)
    {
        var sala = SalaDaSessao.PorCriar();
        if (situacao == SituacaoDaSala.Cancelada) { sala.Cancelar(); return sala; }
        sala.ReservarEvento("evento");
        if (situacao == SituacaoDaSala.PorCancelar) sala.Cancelar();
        if (situacao == SituacaoDaSala.LinkInformado) sala.InformarLink();
        if (situacao == SituacaoDaSala.NaoCriada) sala.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        if (situacao is SituacaoDaSala.AguardandoConferencia or SituacaoDaSala.Configurando or SituacaoDaSala.Pronta) sala.EventoCriado();
        if (situacao is SituacaoDaSala.Configurando or SituacaoDaSala.Pronta) sala.ConferenciaDisponivel("sala");
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true);
        return sala;
    }
}
