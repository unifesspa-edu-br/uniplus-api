namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtualizacaoDasSalasTests
{
    private readonly CenarioDaAgendaDeTeste _cenario = new("VIDEOCONFERENCIA");
    private readonly IGravacaoEmTransacaoCurta _gravacao = Substitute.For<IGravacaoEmTransacaoCurta>();
    private readonly IAgendaDoGoogle _google = Substitute.For<IAgendaDoGoogle>();
    private readonly ISalasDoGoogle _salas = Substitute.For<ISalasDoGoogle>();
    private readonly ICifradorDeLinkDaSala _cifrador = Substitute.For<ICifradorDeLinkDaSala>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly IContatoDaPessoaNoProcessoRepository _contatos = Substitute.For<IContatoDaPessoaNoProcessoRepository>();
    private readonly RegistroDeTeste _logger = new();
    private readonly SessaoAgendada _sessao;
    private bool _emTransacao;

    public AtualizacaoDasSalasTests()
    {
        _cenario.Processos.ObterVersoesAsync(_cenario.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([_cenario.VersaoDaChamada]);
        _sessao = _cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        _sessao.AtualizarSalas(true);
        _cenario.Agenda.ObterNaBancaAsync(_sessao.Id, _sessao.BancaId, Arg.Any<CancellationToken>()).Returns(_sessao);
        _gravacao.ExecutarAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(async chamada =>
            {
                Assert.False(_emTransacao);
                _emTransacao = true;
                try { await chamada.Arg<Func<CancellationToken, Task>>()(chamada.Arg<CancellationToken>()); }
                finally { _emTransacao = false; }
            });
    }

    [Fact]
    public async Task AtualizarAsync_ExcecaoEmUmaSala_TrabalhaOutraForaDaTransacao()
    {
        PrepararFalhaNaPrimeiraSala();
        PrepararSala();
        DateTimeOffset? proxima = await Atualizar();
        await _google.Received(2).CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>());
        Assert.Equal(SituacaoDaSala.Pronta, _sessao.Salas!.Discussao.Situacao);
        Assert.Equal(1, _sessao.Salas.Entrevista.Tentativas);
        Assert.Equal(CenarioDaAgendaDeTeste.Instante, proxima);
        Assert.Equal(SituacaoDosConvites.PorEnviar, _sessao.Salas.Discussao.Convites);
        Assert.NotNull(_sessao.LinkDaDiscussao);
        await _designacoes.DidNotReceiveWithAnyArgs().ListarEmExercicioAsync(default!, default, default);
    }

    [Fact]
    public async Task AtualizarAsync_SalasRecemProntas_EnviaConvitesNaEntregaSeguinte()
    {
        PrepararCriacao();
        PrepararSala();
        Assert.Equal(CenarioDaAgendaDeTeste.Instante, await Atualizar());
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(new RespostaDaAgenda(DesfechoDaAgenda.Concluida));
        Assert.Null(await Atualizar());
        Assert.Equal(SituacaoDosConvites.Enviados, _sessao.Salas!.Entrevista.Convites);
        Assert.Equal(SituacaoDosConvites.Enviados, _sessao.Salas.Discussao.Convites);
        await _google.Received(2).AtualizarConvidadosAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await _designacoes.Received(1).ListarEmExercicioAsync(Arg.Any<IReadOnlyCollection<Guid>>(), _sessao.IniciaEm, Arg.Any<CancellationToken>());
    }

    private void PrepararCriacao() => _google.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>())
        .Returns(chamada => new RespostaDaAgenda(DesfechoDaAgenda.Concluida,
            new("tag", chamada.Arg<EventoAGravar>().Horario, SituacaoDaConferencia.Pronta, "https://meet.google.com/abc")));

    [Fact]
    public async Task AtualizarAsync_FalhaEmUmEnvio_EnviaOutraSala()
    {
        PrepararCriacao();
        PrepararSala();
        await Atualizar();
        int chamadas = 0;
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
            ++chamadas == 1 ? throw new InvalidOperationException() : new RespostaDaAgenda(DesfechoDaAgenda.Concluida));
        Assert.Equal(CenarioDaAgendaDeTeste.Instante.AddSeconds(10), await Atualizar());
        Assert.Equal(SituacaoDosConvites.PorEnviar, _sessao.Salas!.Entrevista.Convites);
        Assert.Equal(SituacaoDosConvites.Enviados, _sessao.Salas.Discussao.Convites);
    }

    [Fact]
    public async Task AtualizarAsync_FalhaNaLeitura_TentaAmbasNovamente()
    {
        PrepararCriacao();
        PrepararSala();
        await Atualizar();
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs(
            Task.FromException<IReadOnlyList<DesignacaoNaBanca>>(new InvalidOperationException()));
        Assert.Equal(CenarioDaAgendaDeTeste.Instante.AddSeconds(10), await Atualizar());
        Assert.Equal(1, _sessao.Salas!.Entrevista.Tentativas);
        Assert.Equal(1, _sessao.Salas.Discussao.Tentativas);
        await _google.DidNotReceiveWithAnyArgs().AtualizarConvidadosAsync(default!, default!, default);
    }

    [Fact]
    public async Task AtualizarAsync_IntegracaoDesligada_MarcaConvitesNaoEnviadosEAceitaTentarDeNovo()
    {
        PrepararCriacao();
        PrepararSala();
        await Atualizar();
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(new RespostaDaAgenda(DesfechoDaAgenda.IntegracaoDesligada));
        Assert.Null(await Atualizar());
        Assert.Equal(SituacaoDaSala.Pronta, _sessao.Salas!.Entrevista.Situacao);
        Assert.Equal(SituacaoDosConvites.NaoEnviados, _sessao.Salas.Entrevista.Convites);
        Assert.Equal(0, _sessao.Salas.Discussao.Tentativas);
        Assert.True(_sessao.Salas.TentarDeNovo());
        Assert.Equal(SituacaoDosConvites.PorEnviar, _sessao.Salas.Entrevista.Convites);
    }

    [Fact]
    public async Task AtualizarAsync_RevisaoMudaDuranteEnvio_RefazNaEntregaSeguinte()
    {
        PrepararCriacao();
        PrepararSala();
        await Atualizar();
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(_ => MudarRevisao());
        Assert.Equal(CenarioDaAgendaDeTeste.Instante, await Atualizar());
        Assert.Equal(SituacaoDosConvites.PorEnviar, _sessao.Salas!.Entrevista.Convites);
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(new RespostaDaAgenda(DesfechoDaAgenda.Concluida));
        Assert.Null(await Atualizar());
        Assert.Equal(SituacaoDosConvites.Enviados, _sessao.Salas.Discussao.Convites);
    }

    private RespostaDaAgenda MudarRevisao()
    {
        _sessao.Salas!.PedirConvites();
        return new(DesfechoDaAgenda.Concluida);
    }

    [Fact]
    public async Task AtualizarAsync_EnvioComEndereco_NaoRegistraEndereco()
    {
        const string endereco = "banca@example.org";
        PrepararCriacao();
        PrepararSala();
        await Atualizar();
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_sessao.BancaId, new("emissor", "conta"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, _sessao.IniciaEm);
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([designacao]);
        _contatos.ListarEmailsInstitucionaisAsync(default, default!, default).ReturnsForAnyArgs([Email.Criar(endereco).Value!]);
        _google.AtualizarConvidadosAsync(default!, default!, default).ReturnsForAnyArgs(new RespostaDaAgenda(DesfechoDaAgenda.Concluida));
        Assert.Null(await Atualizar());
        Assert.NotEmpty(_logger.Mensagens);
        Assert.DoesNotContain(_logger.Mensagens, mensagem => mensagem.Contains(endereco, StringComparison.Ordinal));
    }

    private void PrepararFalhaNaPrimeiraSala()
    {
        int chamadas = 0;
        _google.CriarOuRecuperarAsync(Arg.Any<EventoAGravar>(), Arg.Any<CancellationToken>()).Returns(chamada =>
        {
            Assert.False(_emTransacao);
            if (++chamadas == 1) throw new InvalidOperationException();
            EventoAGravar evento = chamada.Arg<EventoAGravar>();
            return new RespostaDaAgenda(DesfechoDaAgenda.Concluida, new("tag", evento.Horario, SituacaoDaConferencia.Pronta, "https://meet.google.com/abc"));
        });
    }

    private void PrepararSala()
    {
        _salas.LocalizarAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Assert.False(_emTransacao);
            return new RespostaDaSala(DesfechoDaSala.Concluida, new("sala", true, true));
        });
        _salas.RestringirAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => RespostaSemTransacao());
        _salas.DefinirGravacaoAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => RespostaSemTransacao());
        _salas.ConsultarAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ => RespostaSemTransacao());
        _cifrador.CifrarAsync(Arg.Any<LinkDaSala>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Assert.False(_emTransacao);
            return LinkDaSalaCifrado.Reidratar([1]);
        });
    }

    private RespostaDaSala RespostaSemTransacao()
    {
        Assert.False(_emTransacao);
        return new(DesfechoDaSala.Concluida, new("sala", true, true));
    }

    private Task<DateTimeOffset?> Atualizar()
    {
        IParametrosDaEntrevistaRepository parametros = Substitute.For<IParametrosDaEntrevistaRepository>();
        var tomada = new TomadaDaPosseDasSalas(_gravacao, _cenario.Agenda, parametros, _cenario.Configuracoes(), _cenario.Relogio,
            new(_cenario.Processos, _cenario.Codecs, parametros));
        var trabalho = new TrabalhoNaSala(_google, _salas, _cenario.Relogio);
        var registro = new RegistroDoTrabalhoNasSalas(_gravacao, _cenario.Agenda, _cenario.Relogio);
        var convidados = new ConvidadosDasSalas(_cenario.Agenda, _designacoes,
            _contatos, new(_cenario.Agenda, Substitute.For<ILeitorDasRespostasDasInscricoes>(),
            Substitute.For<IConfirmacaoDoEmailDaBancaRepository>()));
        var envio = new EnvioDosConvites(_google, convidados);
        return new AtualizacaoDasSalas(tomada, trabalho, registro, _cifrador, _logger, envio, _cenario.Relogio)
            .AtualizarAsync(new(_sessao.ProcessoSeletivoId, _sessao.BancaId, _sessao.Id), CancellationToken.None);
    }

    private sealed class RegistroDeTeste : ILogger<AtualizacaoDasSalas>
    {
        public List<string> Mensagens { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Mensagens.Add(formatter(state, exception));
    }
}
