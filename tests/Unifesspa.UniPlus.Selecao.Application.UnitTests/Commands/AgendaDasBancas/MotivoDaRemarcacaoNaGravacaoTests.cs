namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

/// <summary>A banca registrou a presença, a sessão terminou e a unidade remarca.</summary>
public sealed class MotivoDaRemarcacaoNaGravacaoTests
{
    private const string Motivo = "Motivo de teste";
    private const string CampoDoMotivo = "motivoDaRemarcacao";
    private const string Invalido = SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido;
    private static readonly DadosDaSessaoNoPedido OutroDia = Presencial with { Inicio = Inicio.AddDays(1), Termino = Termino.AddDays(1) };
    private readonly CenarioDasPresencas _presencas = new();
    private readonly SessaoAgendada _sessao;
    private readonly ParticipantePedido _pessoa;

    public MotivoDaRemarcacaoNaGravacaoTests() => (_sessao, _pessoa) = Agenda.NovaSessao();

    private CenarioDaAgendaDeTeste Agenda => _presencas.Agenda;

    [Fact]
    public async Task Handle_PresencaSemMotivo_RecusaAgendarIncluirEAlterar()
    {
        SessaoAgendada destino = Agenda.NovaSessao(OutroDia).Sessao;
        await RegistrarPresencaAsync();

        await ConferirSemGravarAsync(Agenda, await Agenda.AgendarAsync(OutroDia, _pessoa), (CampoDoMotivo, Invalido));
        await ConferirSemGravarAsync(Agenda, await Agenda.IncluirAsync(destino, _pessoa), (CampoDoMotivo, Invalido));
        await ConferirSemGravarAsync(Agenda, await Agenda.AlterarAsync(_sessao, OutroDia), (CampoDoMotivo, Invalido));
        await Agenda.CifradorDoMotivo.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_Alterar_GuardaOMotivoCifradoNaAlteracao()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = Motivo;

        (await Agenda.AlterarAsync(_sessao, OutroDia)).IsSuccess.Should().BeTrue();

        Agenda.Agenda.Received(1).Adicionar(Arg.Is<AlteracaoDaSessao>(alteracao => alteracao.MotivoDaRemarcacao == MotivoCifrado));
        await Agenda.CifradorDoMotivo.Received(1).CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Incluir_GuardaOMotivoCifradoNaParticipacao()
    {
        SessaoAgendada destino = Agenda.NovaSessao(OutroDia).Sessao;
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = Motivo;

        (await Agenda.IncluirAsync(destino, _pessoa)).IsSuccess.Should().BeTrue();

        Agenda.Agenda.Received(1).Adicionar(Arg.Is<IReadOnlyCollection<ParticipanteDaSessao>>(
            participantes => participantes.Single().MotivoDaRemarcacao == MotivoCifrado));
    }

    [Fact]
    public async Task Handle_Agendar_GuardaOMotivoCifradoNaParticipacao()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = Motivo;

        (await Agenda.AgendarAsync(OutroDia, _pessoa)).IsSuccess.Should().BeTrue();

        Agenda.Agenda.Received(1).Adicionar(Arg.Any<SessaoAgendada>(), Arg.Is<IReadOnlyCollection<ParticipanteDaSessao>>(
            participantes => participantes.Single().MotivoDaRemarcacao == MotivoCifrado));
    }

    [Fact(DisplayName = "A cifra vem antes dos bloqueios, e o registro é lido depois do último")]
    public async Task Handle_Alterar_CifraAntesDosBloqueios()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = Motivo;

        await Agenda.AlterarAsync(_sessao, OutroDia);

        Received.InOrder(() =>
        {
            _ = Agenda.CifradorDoMotivo.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>());
            _ = Agenda.Agenda.TravarSessoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = Agenda.Agenda.ListarRegistrosDaSessaoAsync(_sessao.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_MotivoLongoDemais_RecusaSemCifrar()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = new string(' ', TextoSensivel.TamanhoMaximoEmCaracteres) + "a";

        await ConferirSemGravarAsync(Agenda, await Agenda.AlterarAsync(_sessao, OutroDia), (CampoDoMotivo, CodigosDeValidacao.Tamanho));
        await Agenda.CifradorDoMotivo.DidNotReceiveWithAnyArgs().CifrarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_SemRegistro_RecusaOMotivoQueNaoCabe()
    {
        Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);
        Agenda.PassarOTempoAte(Termino.AddMinutes(1));
        Agenda.MotivoDaRemarcacao = Motivo;

        await ConferirSemGravarAsync(Agenda, await Agenda.AlterarAsync(_sessao, OutroDia), (CampoDoMotivo, Invalido));
    }

    [Fact]
    public async Task Handle_MotivoEmBranco_ContaComoNaoInformado()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = "   ";

        Result<SessaoDaBancaGravadaDto> resultado = await Agenda.AlterarAsync(_sessao, OutroDia);

        await ConferirSemGravarAsync(Agenda, resultado, (CampoDoMotivo, Invalido));
        resultado.Errors.Single().Error.Message.Should().Be(SessaoDaBancaErrors.MotivoDaRemarcacaoAusente().Message);
    }

    [Fact(DisplayName = "Sem a cifra, nada é bloqueado nem gravado")]
    public async Task Handle_FalhaNaCifra_NaoBloqueiaNemGrava()
    {
        await RegistrarPresencaAsync();
        Agenda.MotivoDaRemarcacao = Motivo;
        Agenda.CifradorDoMotivo.CifrarAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("Cifra fora do ar."));

        await Agenda.Invoking(alvo => alvo.AlterarAsync(_sessao, OutroDia)).Should().ThrowAsync<InvalidOperationException>();

        await Agenda.Agenda.DidNotReceiveWithAnyArgs().TravarSessoesAsync(default!, default, default);
        await Agenda.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>A banca registra a presença, a sessão termina e a unidade volta a agendar.</summary>
    private async Task RegistrarPresencaAsync()
    {
        (await _presencas.RegistrarAsync(_sessao, CenarioDasPresencas.Presente(_pessoa.ParticipacaoAnteriorId))).IsSuccess.Should().BeTrue();
        Agenda.PassarOTempoAte(Termino.AddMinutes(1));
        Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);
        Agenda.Unidade.ClearReceivedCalls();
        Agenda.Agenda.ClearReceivedCalls();
    }
}
