namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

public sealed class TrabalhoNaSalaTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData(0, "Tolerância de atraso: não há.")]
    [InlineData(1, "Tolerância de atraso: até 1 minuto depois do horário de início.")]
    [InlineData(15, "Tolerância de atraso: até 15 minutos depois do horário de início.")]
    public async Task ExecutarAsync_AoCriar_EnviaDescricaoDaTolerancia(int? minutos, string? descricao)
    {
        _agenda.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>())
            .Returns(new RespostaDaAgenda(DesfechoDaAgenda.FalhaTemporaria));
        await Servico().ExecutarAsync(Trabalho with { ToleranciaEmMinutos = minutos }, CancellationToken.None);
        await _agenda.Received(1).CriarOuRecuperarAsync(Arg.Is<EventoAGravar>(evento => evento.Descricao == descricao), Arg.Any<CancellationToken>());
    }

    private readonly IAgendaDoGoogle _agenda = Substitute.For<IAgendaDoGoogle>();
    private readonly ISalasDoGoogle _salas = Substitute.For<ISalasDoGoogle>();
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly HorarioDoEvento Horario = new(Agora, Agora.AddHours(1));
    private static readonly TrabalhoDaSala Trabalho = new(SituacaoDaSala.PorCriar, "evento", "marca", null, Horario, true, Agora.AddMinutes(2));
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();

    public TrabalhoNaSalaTests() => _relogio.GetUtcNow().Returns(Agora);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecutarAsync_FalhaEmUmaEscrita_TentaAmbasEConfere(bool falhaRestricao)
    {
        PrepararEvento();
        _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(falhaRestricao ? DesfechoDaSala.FalhaDefinitiva : DesfechoDaSala.Concluida));
        _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(falhaRestricao ? DesfechoDaSala.Concluida : DesfechoDaSala.FalhaDefinitiva));
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", false, null)));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.FalhaDefinitiva, resultado.Desfecho);
        Received.InOrder(() => { _ = _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()); _ = _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()); _ = _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()); });
    }

    [Theory]
    [InlineData(DesfechoDaAgenda.Ausente, (int)DesfechoDoTrabalho.EventoAusente)]
    [InlineData(DesfechoDaAgenda.DeOutraOperacao, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(DesfechoDaAgenda.IntegracaoDesligada, (int)DesfechoDoTrabalho.IntegracaoDesligada)]
    [InlineData(DesfechoDaAgenda.FalhaTemporaria, (int)DesfechoDoTrabalho.Incompleto)]
    public async Task ExecutarAsync_RespostaDaAgenda_TraduzDesfecho(DesfechoDaAgenda resposta, int esperado)
    {
        _agenda.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(resposta));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
    }

    [Fact]
    public async Task ExecutarAsync_PrazoVenceAposCriacao_PreservaProgresso()
    {
        PrepararEvento();
        _relogio.GetUtcNow().Returns(Agora, Agora.AddMinutes(2));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.True(resultado.EventoCriado);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        await _salas.DidNotReceiveWithAnyArgs().LocalizarAsync(default!, default);
    }

    [Theory]
    [InlineData(SituacaoDaSala.PorCancelar)]
    [InlineData(SituacaoDaSala.LinkInformado)]
    public async Task ExecutarAsync_CancelamentoAusente_Conclui(SituacaoDaSala situacao)
    {
        _agenda.CancelarAsync("evento", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Ausente));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = situacao }, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Cancelado, resultado.Desfecho);
    }

    [Theory]
    [InlineData(DesfechoDaAgenda.Concluida, (int)DesfechoDoTrabalho.Cancelado)]
    [InlineData(DesfechoDaAgenda.IntegracaoDesligada, (int)DesfechoDoTrabalho.IntegracaoDesligada)]
    public async Task ExecutarAsync_Cancelamento_RetornaDesfecho(DesfechoDaAgenda resposta, int esperado)
    {
        _agenda.CancelarAsync("evento", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(resposta));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.PorCancelar }, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
    }

    [Fact]
    public async Task ExecutarAsync_PrazoVencido_NaoCancela()
    {
        _relogio.GetUtcNow().Returns(Trabalho.ComecarAte);
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.PorCancelar }, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        await _agenda.DidNotReceiveWithAnyArgs().CancelarAsync(default!, default);
    }

    [Fact]
    public async Task ExecutarAsync_CancelamentoDoChamador_PropagaCancelamento()
    {
        using var fonte = new CancellationTokenSource();
        await fonte.CancelAsync();
        _agenda.CancelarAsync("evento", fonte.Token).Returns<Task<RespostaDaAgenda>>(_ => throw new OperationCanceledException(fonte.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.PorCancelar }, fonte.Token));
    }

    [Theory]
    [InlineData(SituacaoDaConferencia.Pendente, (int)DesfechoDoTrabalho.Incompleto)]
    [InlineData(SituacaoDaConferencia.Falhou, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    public async Task ExecutarAsync_ConferenciaIndisponivel_PreservaEvento(SituacaoDaConferencia situacao, int esperado)
    {
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("tag", Horario, situacao, null)));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.AguardandoConferencia }, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
        await _salas.DidNotReceiveWithAnyArgs().LocalizarAsync(default!, default);
    }

    [Fact]
    public async Task ExecutarAsync_DuasVersoesDivergentes_TentaComNovaLeitura()
    {
        HorarioDoEvento antigo = new(Agora.AddHours(1), Agora.AddHours(2));
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("primeira", antigo, SituacaoDaConferencia.Pendente, null)), new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("segunda", antigo, SituacaoDaConferencia.Pendente, null)));
        _agenda.MudarHorarioAsync("evento", Arg.Any<string>(), Horario, Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.VersaoDivergente));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.Configurando }, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        Received.InOrder(() => { _ = _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()); _ = _agenda.MudarHorarioAsync("evento", "primeira", Horario, Arg.Any<CancellationToken>()); _ = _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()); _ = _agenda.MudarHorarioAsync("evento", "segunda", Horario, Arg.Any<CancellationToken>()); });
    }

    [Fact]
    public async Task ExecutarAsync_ConfiguracaoConfirmadaNaLeitura_Conclui()
    {
        PrepararEvento();
        _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", true, true)));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Concluido, resultado.Desfecho);
        Assert.True(resultado.Restrita && resultado.GravacaoConfere);
    }

    [Theory]
    [InlineData(DesfechoDaSala.IntegracaoDesligada, (int)DesfechoDoTrabalho.IntegracaoDesligada)]
    [InlineData(DesfechoDaSala.FalhaDefinitiva, (int)DesfechoDoTrabalho.FalhaDefinitiva)]
    [InlineData(DesfechoDaSala.FalhaTemporaria, (int)DesfechoDoTrabalho.Incompleto)]
    [InlineData(DesfechoDaSala.Ausente, (int)DesfechoDoTrabalho.Incompleto)]
    public async Task ExecutarAsync_LocalizacaoFalha_PreservaEventoELink(DesfechoDaSala resposta, int esperado)
    {
        PrepararEvento();
        _salas.LocalizarAsync("link", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(resposta));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho, CancellationToken.None);
        Assert.Equal((DesfechoDoTrabalho)esperado, resultado.Desfecho);
        Assert.True(resultado.EventoCriado);
        Assert.Equal("link", resultado.Link);
    }

    [Fact]
    public async Task ExecutarAsync_SalaJaIdentificada_NaoLocalizaNovamente()
    {
        _agenda.ConsultarAsync("evento", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("tag", Horario, SituacaoDaConferencia.Pronta, "link")));
        _salas.RestringirAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.DefinirGravacaoAsync("sala", true, Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida));
        _salas.ConsultarAsync("sala", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", true, null)));
        ResultadoDaSala resultado = await Servico().ExecutarAsync(Trabalho with { Situacao = SituacaoDaSala.Configurando, SalaId = "sala" }, CancellationToken.None);
        Assert.Equal(DesfechoDoTrabalho.Incompleto, resultado.Desfecho);
        Assert.False(resultado.GravacaoConfere);
        await _salas.DidNotReceiveWithAnyArgs().LocalizarAsync(default!, default);
    }

    private TrabalhoNaSala Servico() => new(_agenda, _salas, _relogio);

    private void PrepararEvento()
    {
        _agenda.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("tag", Horario, SituacaoDaConferencia.Pronta, "link")));
        _salas.LocalizarAsync("link", Arg.Any<CancellationToken>()).Returns(new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", false, null)));
    }
}
