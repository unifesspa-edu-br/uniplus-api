namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RegistroDoTrabalhoNasSalasTests
{
    private readonly CenarioDaAgendaDeTeste _cenario = new("VIDEOCONFERENCIA");
    private readonly IGravacaoEmTransacaoCurta _gravacao = Substitute.For<IGravacaoEmTransacaoCurta>();
    private readonly SessaoAgendada _sessao;
    private readonly PosseDasSalas _posse;
    private static readonly DateTimeOffset Agora = CenarioDaAgendaDeTeste.Instante;
    private static readonly ResultadoDaSala Concluido = new(DesfechoDoTrabalho.Concluido, true, "sala", "https://meet.google.com/abc", true, true);
    private static readonly ResultadoDaSala Incompleto = new(DesfechoDoTrabalho.Incompleto, false, null, null, false, false);
    private static readonly LinkDaSalaCifrado Link = LinkDaSalaCifrado.Reidratar([1]);

    public RegistroDoTrabalhoNasSalasTests()
    {
        _gravacao.ExecutarAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<Func<CancellationToken, Task>>()(chamada.Arg<CancellationToken>()));
        _sessao = _cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        _sessao.AtualizarSalas(true);
        _cenario.Agenda.ObterNaBancaAsync(_sessao.Id, _sessao.BancaId, Arg.Any<CancellationToken>()).Returns(_sessao);
        _sessao.Salas!.Entrevista.ReservarEvento("entrevista");
        _sessao.Salas.Discussao.ReservarEvento("discussao");
        Guid id = Guid.NewGuid();
        _sessao.Salas.TomarPosse(id, Agora);
        _posse = new(id, _sessao.Salas.PosseAte!.Value, _sessao.Salas.Revisao, Trabalho("entrevista"), Trabalho("discussao"));
    }

    [Fact]
    public async Task RegistrarAsync_UmaSalaProntaOutraPendente_GravaLinkEAgendaTentativa()
    {
        DateTimeOffset? proxima = await Registrar(new(Concluido, Incompleto, Link, null));
        Assert.Equal(SituacaoDaSala.Pronta, _sessao.Salas!.Entrevista.Situacao);
        Assert.Same(Link, _sessao.LinkDaEntrevista);
        Assert.Equal(Agora, proxima);
        Assert.Equal(SituacaoDosConvites.PorEnviar, _sessao.Salas.Entrevista.Convites);
        Assert.Equal(Agora.AddSeconds(10), _sessao.Salas.Discussao.ProximaTentativaEm);
        Assert.Null(_sessao.Salas.PosseId);
    }

    [Fact]
    public async Task RegistrarAsync_RevisaoMudou_NaoConfirmaGravacaoAntiga()
    {
        _sessao.Salas!.Reconfigurar();
        DateTimeOffset? proxima = await Registrar(new(Concluido, Concluido, Link, Link));
        Assert.Equal(Agora, proxima);
        Assert.Equal(SituacaoDaSala.Configurando, _sessao.Salas.Discussao.Situacao);
        Assert.False(_sessao.Salas.Discussao.GravacaoConfirmada);
        Assert.Null(_sessao.LinkDaDiscussao);
        Assert.Null(_sessao.Salas.PosseId);
    }

    [Fact]
    public async Task RegistrarAsync_PossePerdida_NaoLiberaPosseDeOutraEntrega()
    {
        Guid outra = Guid.NewGuid();
        _sessao.Salas!.TomarPosse(outra, Agora.AddMinutes(3));
        Assert.Equal(Agora, await Registrar(new(Concluido, Concluido, Link, Link)));
        Assert.Equal(outra, _sessao.Salas.PosseId);
        Assert.False(_sessao.Salas.Entrevista.RestricaoConfirmada);
    }

    [Fact]
    public async Task RegistrarAsync_IntegracaoDesligada_MarcaNaoCriadaEAceitaTentarDeNovo()
    {
        ResultadoDaSala desligada = Incompleto with { Desfecho = DesfechoDoTrabalho.IntegracaoDesligada };
        Assert.Null(await Registrar(new(desligada, desligada, null, null)));
        Assert.Null(_sessao.Salas!.PosseId);
        Assert.Equal(0, _sessao.Salas.Entrevista.Tentativas);
        Assert.Equal(SituacaoDaSala.NaoCriada, _sessao.Salas.Entrevista.Situacao);
        Assert.Null(_sessao.Salas.Entrevista.ProximaTentativaEm);
        Assert.True(_sessao.Salas.TentarDeNovo());
        Assert.Equal(SituacaoDaSala.PorCriar, _sessao.Salas.Entrevista.Situacao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegistrarAsync_IntegracaoDesligadaComEvento_AgendaCancelamento(bool manual)
    {
        if (manual) _sessao.Salas!.Entrevista.InformarLink();
        else _sessao.Salas!.Entrevista.Cancelar();
        ResultadoDaSala desligada = Incompleto with { Desfecho = DesfechoDoTrabalho.IntegracaoDesligada };
        Assert.Equal(Agora.AddMinutes(15), await Registrar(new(desligada, desligada, null, null)));
        Assert.Equal(Agora.AddMinutes(15), _sessao.Salas.Entrevista.ProximaTentativaEm);
        Assert.Null(_sessao.Salas.Discussao.ProximaTentativaEm);
        await RegistrarCancelamento();
        Assert.False(_sessao.Salas.Entrevista.TemTrabalhoPendente);
    }

    [Fact]
    public async Task RegistrarAsync_UmaIntegracaoDesligada_AgendaCancelamentoDaOutra()
    {
        _sessao.Salas!.Entrevista.Cancelar();
        ResultadoDaSala desligada = Incompleto with { Desfecho = DesfechoDoTrabalho.IntegracaoDesligada };
        Assert.Equal(Agora.AddSeconds(10), await Registrar(new(desligada, Incompleto, null, null)));
        Assert.Equal(Agora.AddMinutes(15), _sessao.Salas.Entrevista.ProximaTentativaEm);
    }

    [Fact]
    public async Task RegistrarAsync_IntegracaoReligada_CancelaEventoNaProximaTentativa()
    {
        _sessao.Salas!.Entrevista.Cancelar();
        ResultadoDaSala desligada = Incompleto with { Desfecho = DesfechoDoTrabalho.IntegracaoDesligada };
        DateTimeOffset proxima = (await Registrar(new(desligada, desligada, null, null)))!.Value;
        _cenario.PassarOTempoAte(proxima);
        IAgendaDoGoogle google = Substitute.For<IAgendaDoGoogle>();
        google.CancelarAsync("entrevista", Arg.Any<CancellationToken>()).Returns(new RespostaDaAgenda(DesfechoDaAgenda.Concluida));
        TrabalhoDaSala trabalho = Trabalho("entrevista") with { Situacao = SituacaoDaSala.PorCancelar, ComecarAte = proxima.AddMinutes(1) };
        ResultadoDaSala resultado = await new TrabalhoNaSala(google, Substitute.For<ISalasDoGoogle>(), _cenario.Relogio).ExecutarAsync(trabalho, CancellationToken.None);
        await RegistrarCancelamentoDepois(proxima, trabalho, resultado);
        await google.Received(1).CancelarAsync("entrevista", Arg.Any<CancellationToken>());
        Assert.Equal(SituacaoDaSala.Cancelada, _sessao.Salas.Entrevista.Situacao);
    }

    private async Task RegistrarCancelamentoDepois(DateTimeOffset agora, TrabalhoDaSala trabalho, ResultadoDaSala resultado)
    {
        Guid id = Guid.NewGuid();
        _sessao.Salas!.TomarPosse(id, agora);
        PosseDasSalas posse = new(id, _sessao.Salas.PosseAte!.Value, _sessao.Salas.Revisao, trabalho, null);
        await new RegistroDoTrabalhoNasSalas(_gravacao, _cenario.Agenda, _cenario.Relogio).RegistrarAsync(
            new(_sessao.ProcessoSeletivoId, _sessao.BancaId, _sessao.Id), posse, new(resultado, null, null, null), CancellationToken.None);
    }

    [Fact]
    public async Task RegistrarAsync_SessaoAusente_NaoAgenda()
    {
        _cenario.Agenda.ObterNaBancaAsync(_sessao.Id, _sessao.BancaId, Arg.Any<CancellationToken>()).Returns((SessaoAgendada?)null);
        Assert.Null(await Registrar(new(Concluido, Concluido, Link, Link)));
    }

    [Fact]
    public async Task RegistrarAsync_TrabalhoNaoExecutado_AgendaImediatamente()
    {
        Assert.Equal(Agora, await Registrar(new(Concluido, null, Link, null)));
    }

    [Fact]
    public async Task RegistrarAsync_LinkInformadoDuranteTrabalho_PreservaLinkEAgendaCancelamento()
    {
        LinkDaSalaCifrado manual = LinkDaSalaCifrado.Reidratar([2]);
        LinksConferidos conferidos = _sessao.ConferirLinks(new("https://meet.google.com/manual", null), new(null, null), Agora, false).Value!;
        _sessao.InformarLinks(conferidos, manual, null, CenarioDaAgendaDeTeste.Presidencia, []);
        _sessao.Salas!.Entrevista.InformarLink();
        Assert.Equal(Agora, await Registrar(new(Concluido, Concluido, Link, Link)));
        Assert.Same(manual, _sessao.LinkDaEntrevista);
        Assert.True(_sessao.Salas.Entrevista.TemEventoALimpar);
        await RegistrarCancelamento();
        Assert.False(_sessao.Salas.Entrevista.TemEventoALimpar);
        Assert.Same(manual, _sessao.LinkDaEntrevista);
    }

    private async Task RegistrarCancelamento()
    {
        Guid id = Guid.NewGuid();
        _sessao.Salas!.TomarPosse(id, Agora);
        PosseDasSalas nova = new(id, _sessao.Salas.PosseAte!.Value, _sessao.Salas.Revisao,
            Trabalho("entrevista") with { Situacao = _sessao.Salas.Entrevista.Situacao }, null);
        ResultadoDaSala cancelado = Incompleto with { Desfecho = DesfechoDoTrabalho.Cancelado };
        await new RegistroDoTrabalhoNasSalas(_gravacao, _cenario.Agenda, _cenario.Relogio).RegistrarAsync(
            new(_sessao.ProcessoSeletivoId, _sessao.BancaId, _sessao.Id), nova, new(cancelado, null, null, null), CancellationToken.None);
    }

    private Task<DateTimeOffset?> Registrar(ResultadosDasSalas resultados) =>
        new RegistroDoTrabalhoNasSalas(_gravacao, _cenario.Agenda, _cenario.Relogio).RegistrarAsync(
            new AtualizarSalasDaSessao(_sessao.ProcessoSeletivoId, _sessao.BancaId, _sessao.Id), _posse, resultados, CancellationToken.None);

    private static TrabalhoDaSala Trabalho(string evento) => new(SituacaoDaSala.PorCriar, evento, "marca", null,
        new(Agora, Agora.AddHours(1)), true, Agora.AddMinutes(1));
}
