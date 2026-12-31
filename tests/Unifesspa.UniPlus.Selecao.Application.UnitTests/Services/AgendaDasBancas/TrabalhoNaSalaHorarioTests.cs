namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class TrabalhoNaSalaHorarioTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly HorarioDoEvento Horario = new(Agora, Agora.AddHours(1));
    private static readonly HorarioDoEvento Antigo = new(Agora.AddHours(1), Agora.AddHours(2));
    private static readonly TrabalhoDaSala Trabalho = new(SituacaoDaSala.Configurando, "evento", "marca", null, Horario, true, Agora.AddMinutes(2));
    private readonly IAgendaDoGoogle _agenda = Substitute.For<IAgendaDoGoogle>();
    private readonly ISalasDoGoogle _salas = Substitute.For<ISalasDoGoogle>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    public TrabalhoNaSalaHorarioTests() => _relogio.GetUtcNow().Returns(Agora);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecutarAsync_VersaoDivergente_HorarioCorrigido(bool corrigidoNaLeitura)
    {
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(Evento(Antigo), EventoPronto(corrigidoNaLeitura ? Horario : Antigo));
        _agenda.MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>())
            .Returns(new RespostaDaAgenda(DesfechoDaAgenda.VersaoDivergente), EventoPronto(Horario));
        _salas.LocalizarAsync("link", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", false, null)));
        _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", true, true)));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Concluido, resultado.Desfecho);
        await _agenda.Received(corrigidoNaLeitura ? 1 : 2).MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 2, 1)]
    public async Task ExecutarAsync_PrazoVenceDuranteAjuste_NaoIniciaProximaChamada(int leituraDoRelogio, int consultas, int ajustes)
    {
        PrepararConsulta(Antigo);
        _agenda.MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.VersaoDivergente));
        int leituras = 0;
        _relogio.GetUtcNow().Returns(_ => ++leituras >= leituraDoRelogio ? Trabalho.ComecarAte : Agora);
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        await _agenda.Received(consultas).ConsultarAsync("evento", Arg.Any<CancellationToken>());
        await _agenda.Received(ajustes).MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ExecutarAsync_IntegracaoDesligadaNaAgenda_Interrompe(int etapa)
    {
        var desligada = new RespostaDaAgenda(DesfechoDaAgenda.IntegracaoDesligada);
        var divergente = new RespostaDaAgenda(DesfechoDaAgenda.VersaoDivergente);
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(etapa == 1 ? desligada : Evento(Antigo), etapa == 3 ? desligada : Evento(Antigo));
        _agenda.MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>()).Returns(etapa == 2 ? desligada : divergente, desligada);
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.IntegracaoDesligada, resultado.Desfecho);
        await _agenda.Received(etapa > 2 ? 2 : 1).ConsultarAsync("evento", Arg.Any<CancellationToken>());
        await _agenda.Received(etapa == 1 ? 0 : etapa == 4 ? 2 : 1).MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>());
    }

    private void PrepararConsulta(HorarioDoEvento releitura) =>
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(Evento(Antigo), Evento(releitura));

    private static RespostaDaAgenda Evento(HorarioDoEvento horario) =>
        new(DesfechoDaAgenda.Concluida, new("tag", horario, SituacaoDaConferencia.Pendente, null));

    private static RespostaDaAgenda EventoPronto(HorarioDoEvento horario) =>
        new(DesfechoDaAgenda.Concluida, new("tag", horario, SituacaoDaConferencia.Pronta, "link"));

    private TrabalhoNaSala Servico() => new(_agenda, _salas, _relogio);
}
