namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class RecusasDoAgendamentoTests
{
    private static readonly (string? Campo, string Codigo)[] SequenciaDoContrato =
    [
        ("participantes[3].convocacaoId", CodigosDeValidacao.Regra),
        ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
        ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
        ("participantes[2].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
        ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
        ("participantes", SessaoDaBancaErrorCodes.VideoconferenciaComVariasPessoas),
        ("participantes[1].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou),
        ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipanteIndisponivel),
    ];

    private static readonly DateTimeOffset AntesDoDia = InstanteEmBelem.Em(2027, 2, 2, 9);
    private static readonly DadosDaSessaoNoPedido TudoErrado = new(AntesDoDia, AntesDoDia, Local);

    [Fact]
    public async Task Handle_PedidoVazio_DevolveTodosOsObrigatoriosSemBloquearPessoas()
    {
        CenarioDaAgendaDeTeste cenario = new();

        await ConferirSemGravarAsync(cenario, await cenario.AgendarNaChamadaAsync(null, new DadosDaSessaoNoPedido(null, null, null), null),
            ("chamadaId", CodigosDeValidacao.Obrigatorio), ("inicio", CodigosDeValidacao.Obrigatorio),
            ("termino", CodigosDeValidacao.Obrigatorio), ("participantes", CodigosDeValidacao.Obrigatorio));

        await cenario.Agenda.DidNotReceive().ObterChamadaAsync(Arg.Any<BancaNaChamada>(), Arg.Any<CancellationToken>());
        await cenario.Avaliacoes.DidNotReceive().TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "As recusas do pedido, da sessão e das pessoas vêm juntas, na ordem do contrato")]
    public async Task Handle_TudoErradoNaVideoconferencia_DevolveASequenciaCompleta()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        ParticipantePedido emAndamento = cenario.PessoaDeSessaoEmAndamento();
        ParticipantePedido semCitarASessao = cenario.NovaSessao().Pessoa with { ParticipacaoAnteriorId = null };

        await ConferirSemGravarAsync(cenario,
            await cenario.AgendarAsync(TudoErrado, emAndamento, semCitarASessao, new(Guid.CreateVersion7(), null), emAndamento),
            SequenciaDoContrato);
    }

    [Fact]
    public async Task Handle_CemPessoas_AgendaECentoEUmaRecusaSemConsultarNemBloquear()
    {
        CenarioDaAgendaDeTeste cenario = new();
        ParticipantePedido[] pessoas = [.. Enumerable.Range(0, 101).Select(_ => cenario.NovaPessoa())];

        await ConferirSemGravarAsync(cenario, await cenario.AgendarAsync(Presencial, pessoas), ("participantes", CodigosDeValidacao.Tamanho));
        await cenario.Avaliacoes.DidNotReceive().TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        (await cenario.AgendarAsync(Presencial, pessoas[1..])).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ChamadaDesconhecida_RecusaCadaPessoaSemConferirAFormaNemODia()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");

        await ConferirSemGravarAsync(cenario,
            await cenario.AgendarNaChamadaAsync(Guid.CreateVersion7(), Videoconferencia with { Local = Local }, cenario.NovaPessoa(), cenario.NovaPessoa()),
            ("participantes[0].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada),
            ("participantes[1].convocacaoId", SessaoDaBancaErrorCodes.ParticipanteForaDaChamada));
    }

    [Fact]
    public async Task Handle_BancaSemFormaNaVersaoDaChamada_RecusaSemConferirOLocal()
    {
        CenarioDaAgendaDeTeste cenario = new(forma: null);

        await ConferirSemGravarAsync(cenario, await cenario.AgendarAsync(Presencial with { Local = null }, cenario.NovaPessoa()),
            (null, SessaoDaBancaErrorCodes.FormaNaoDeclarada));
    }

    [Fact]
    public async Task Handle_EnvioProrrogado_ContaODiaPermitidoDoNovoFim()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.TerminarOEnvioEm(InstanteEmBelem.Em(2027, 2, 5, 23, 59));

        await ConferirSemGravarAsync(cenario, await cenario.AgendarAsync(Presencial, cenario.NovaPessoa()), ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public async Task Handle_PessoaGanhouSessaoDuranteAEspera_Recusa()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (_, ParticipantePedido pessoa) = cenario.NovaSessao();

        await ConferirSemGravarAsync(cenario, await cenario.AgendarAsync(Presencial, pessoa with { ParticipacaoAnteriorId = null }),
            ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.ParticipacaoMudou));
    }

    [Fact]
    public async Task Handle_Recusa_NaoMudaASessaoDeOrigem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao();

        await cenario.AgendarAsync(Presencial with { Termino = Inicio }, pessoa);

        origem.VersaoDaSessao.Should().Be(1);
    }
}
