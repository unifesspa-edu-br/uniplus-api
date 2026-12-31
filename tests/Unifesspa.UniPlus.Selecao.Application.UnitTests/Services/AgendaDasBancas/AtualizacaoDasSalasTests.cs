namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtualizacaoDasSalasTests
{
    private readonly CenarioDaAgendaDeTeste _cenario = new("VIDEOCONFERENCIA");
    private readonly IGravacaoEmTransacaoCurta _gravacao = Substitute.For<IGravacaoEmTransacaoCurta>();
    private readonly IAgendaDoGoogle _google = Substitute.For<IAgendaDoGoogle>();
    private readonly ISalasDoGoogle _salas = Substitute.For<ISalasDoGoogle>();
    private readonly ICifradorDeLinkDaSala _cifrador = Substitute.For<ICifradorDeLinkDaSala>();
    private readonly SessaoAgendada _sessao;
    private bool _emTransacao;

    public AtualizacaoDasSalasTests()
    {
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
        Assert.Equal(CenarioDaAgendaDeTeste.Instante.AddSeconds(10), proxima);
        Assert.NotNull(_sessao.LinkDaDiscussao);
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
        var tomada = new TomadaDaPosseDasSalas(_gravacao, _cenario.Agenda, Substitute.For<IParametrosDaEntrevistaRepository>(), _cenario.Configuracoes(), _cenario.Relogio);
        var trabalho = new TrabalhoNaSala(_google, _salas, _cenario.Relogio);
        var registro = new RegistroDoTrabalhoNasSalas(_gravacao, _cenario.Agenda, _cenario.Relogio);
        return new AtualizacaoDasSalas(tomada, trabalho, registro, _cifrador, NullLogger<AtualizacaoDasSalas>.Instance)
            .AtualizarAsync(new(_sessao.ProcessoSeletivoId, _sessao.BancaId, _sessao.Id), CancellationToken.None);
    }
}
