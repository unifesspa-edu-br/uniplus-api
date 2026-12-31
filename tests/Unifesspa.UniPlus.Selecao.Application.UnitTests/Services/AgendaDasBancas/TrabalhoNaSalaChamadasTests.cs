namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class TrabalhoNaSalaChamadasTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly HorarioDoEvento Horario = new(Agora, Agora.AddHours(1));
    private static readonly TrabalhoDaSala Trabalho = new(SituacaoDaSala.PorCriar, "evento", "marca", null, Horario, true, Agora.AddMinutes(2));
    private readonly IAgendaDoGoogle _agenda = Substitute.For<IAgendaDoGoogle>();
    private readonly ISalasDoGoogle _salas = Substitute.For<ISalasDoGoogle>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    public TrabalhoNaSalaChamadasTests()
    {
        _relogio.GetUtcNow().Returns(Agora);
        _agenda.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("tag", Horario, SituacaoDaConferencia.Pronta, "link")));
        _salas.LocalizarAsync("link", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", false, null)));
        _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", true, true)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ExecutarAsync_PrazoVenceAntesDeChamada_NaoIniciaChamada(int etapa)
    {
        int leituras = 0;
        _relogio.GetUtcNow().Returns(_ => ++leituras >= etapa ? Trabalho.ComecarAte : Agora);
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        await _agenda.Received(etapa > 1 ? 1 : 0).CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>());
        await _salas.Received(etapa > 2 ? 1 : 0).LocalizarAsync("link", Arg.Any<CancellationToken>());
        await _salas.Received(etapa > 3 ? 1 : 0).RestringirAsync("sala", Arg.Any<CancellationToken>());
        await _salas.Received(etapa > 4 ? 1 : 0).DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>());
        await _salas.DidNotReceive().ConsultarAsync("sala", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ExecutarAsync_IntegracaoDesligadaNaSala_Interrompe(int etapa)
    {
        var desligada = new RespostaDaSala(DesfechoDaSala.IntegracaoDesligada);
        if (etapa == 1) _salas.LocalizarAsync("link", Arg.Any<CancellationToken>()).Returns(desligada);
        if (etapa == 2) _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(desligada);
        if (etapa == 3) _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(desligada);
        if (etapa == 4) _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(desligada);
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.IntegracaoDesligada, resultado.Desfecho);
        await _salas.Received(etapa > 1 ? 1 : 0).RestringirAsync("sala", Arg.Any<CancellationToken>());
        await _salas.Received(etapa > 2 ? 1 : 0).DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>());
        await _salas.Received(etapa > 3 ? 1 : 0).ConsultarAsync("sala", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(DesfechoDaSala.FalhaTemporaria, (int)DesfechoDoTrabalho.Incompleto)]
    [InlineData(DesfechoDaSala.FalhaDefinitiva, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(DesfechoDaSala.Ausente, (int)DesfechoDoTrabalho.Incompleto)]
    public async Task ExecutarAsync_ConferenciaDaSalaFalha_RetornaDesfecho(DesfechoDaSala resposta, int esperado)
    {
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(resposta));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
    }

    private TrabalhoNaSala Servico() => new(_agenda, _salas, _relogio);
}
