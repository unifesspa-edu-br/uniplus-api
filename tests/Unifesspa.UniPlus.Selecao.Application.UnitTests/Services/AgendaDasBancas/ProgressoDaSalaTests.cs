namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class ProgressoDaSalaTests
{
    [Fact]
    public void AplicarProgresso_ConvitesComRevisaoMudada_NaoRegistraEnvio()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        sala.EventoCriado();
        sala.ConferenciaDisponivel("sala");
        sala.RegistrarConfiguracao(true, true);
        ResultadoDaSala enviado = Resultado() with { Desfecho = DesfechoDoTrabalho.ConvitesEnviados };
        AplicacaoDoResultado.AplicarProgresso(sala, SituacaoDaSala.Pronta, "evento", enviado);
        Assert.Equal(SituacaoDosConvites.PorEnviar, sala.Convites);
        Assert.True(sala.TemTrabalhoPendente);
    }

    [Fact]
    public void AplicarProgresso_RevisaoMudou_PreservaApenasEventoESala()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        AplicacaoDoResultado.AplicarProgresso(sala, SituacaoDaSala.PorCriar, "evento", Resultado());
        Assert.Equal(SituacaoDaSala.Configurando, sala.Situacao);
        Assert.Equal("sala", sala.SalaId);
        Assert.False(sala.RestricaoConfirmada);
        Assert.False(sala.GravacaoConfirmada);
        Assert.Equal(0, sala.Tentativas);
        Assert.Null(sala.ProximaTentativaEm);
    }

    [Fact]
    public void AplicarProgresso_EventoMudou_IgnoraResultado()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("outro");
        AplicacaoDoResultado.AplicarProgresso(sala, SituacaoDaSala.PorCriar, "evento", Resultado());
        Assert.Equal(SituacaoDaSala.PorCriar, sala.Situacao);
        Assert.Equal("outro", sala.EventoId);
        Assert.Null(sala.SalaId);
    }

    [Fact]
    public void AplicarProgresso_LinkInformado_PreservaSituacao()
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        sala.InformarLink();
        AplicacaoDoResultado.AplicarProgresso(sala, SituacaoDaSala.PorCriar, "evento", Resultado());
        Assert.Equal(SituacaoDaSala.LinkInformado, sala.Situacao);
        Assert.Null(sala.SalaId);
    }

    private static ResultadoDaSala Resultado() => new(DesfechoDoTrabalho.Concluido, true, "sala", "link", true, true);
}
