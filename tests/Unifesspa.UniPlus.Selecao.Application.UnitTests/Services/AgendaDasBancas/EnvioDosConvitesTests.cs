namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class EnvioDosConvitesTests
{
    private readonly IAgendaDoGoogle _google = Substitute.For<IAgendaDoGoogle>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch;
    private static readonly TrabalhoDaSala Sala = new(SituacaoDaSala.Pronta, "evento", "marca", "sala",
        new(Agora, Agora.AddHours(1)), true, Agora.AddMinutes(1));

    [Theory]
    [InlineData(DesfechoDaAgenda.Concluida, false, DesfechoDoTrabalho.ConvitesEnviados)]
    [InlineData(DesfechoDaAgenda.Concluida, true, DesfechoDoTrabalho.ConvitesEnviadosSemTodaABanca)]
    [InlineData(DesfechoDaAgenda.IntegracaoDesligada, false, DesfechoDoTrabalho.IntegracaoDesligada)]
    [InlineData(DesfechoDaAgenda.FalhaDefinitiva, false, DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(DesfechoDaAgenda.Ausente, false, DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(DesfechoDaAgenda.VersaoDivergente, false, DesfechoDoTrabalho.Incompleto)]
    public async Task EnviarAsync_RespostaDaAgenda_RegistraDesfecho(DesfechoDaAgenda resposta, bool faltaEmail, object esperado)
    {
        _google.AtualizarConvidadosAsync("evento", Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new RespostaDaAgenda(resposta));
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Agora);
        ResultadoDaSala resultado = await Servico().EnviarAsync(Sala, ["banca@example.org"], faltaEmail, relogio, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
        await _google.Received(1).AtualizarConvidadosAsync("evento", Arg.Is<IReadOnlyCollection<string>>(e => e.Contains("banca@example.org")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EnviarAsync_PrazoEncerrado_NaoChamaAgenda()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Sala.ComecarAte);
        ResultadoDaSala resultado = await Servico().EnviarAsync(Sala, [], false, relogio, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        await _google.DidNotReceiveWithAnyArgs().AtualizarConvidadosAsync(default!, default!, default);
    }

    [Fact]
    public async Task EnviarAsync_EventoAusente_RegistraConvitesNaoEnviados()
    {
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(new RespostaDaAgenda(DesfechoDaAgenda.Ausente));
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Agora);
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        sala.ReservarEvento("evento");
        sala.EventoCriado();
        sala.ConferenciaDisponivel("sala");
        sala.RegistrarConfiguracao(true, true);
        ResultadoDaSala resultado = await Servico().EnviarAsync(Sala, [], false, relogio, CancellationToken.None);
        AplicacaoDoResultado.Aplicar(sala, SituacaoDaSala.Pronta, resultado, Agora);
        Assert.Equal(SituacaoDosConvites.NaoEnviados, sala.Convites);
        Assert.Null(sala.ProximaTentativaEm);
    }

    private EnvioDosConvites Servico() => new(_google, new ConvidadosDasSalas(
        Substitute.For<IAgendaDasBancasRepository>(), _designacoes, Substitute.For<IContatoDaPessoaNoProcessoRepository>(),
        new(Substitute.For<IAgendaDasBancasRepository>(), Substitute.For<ILeitorDasRespostasDasInscricoes>(),
            Substitute.For<IConfirmacaoDoEmailDaBancaRepository>())));
}
