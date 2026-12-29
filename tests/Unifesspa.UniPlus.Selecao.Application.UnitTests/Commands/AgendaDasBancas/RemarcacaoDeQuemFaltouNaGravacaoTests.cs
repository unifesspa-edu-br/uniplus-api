namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

/// <summary>Enquanto a falta vale, a unidade não marca a pessoa em outra sessão nem muda a sessão dela.</summary>
public sealed class RemarcacaoDeQuemFaltouNaGravacaoTests
{
    private const string CampoDaPessoa = "participantes[0].participacaoAnteriorId";
    private static readonly DadosDaSessaoNoPedido OutroDia = Presencial with { Inicio = Inicio.AddDays(1), Termino = Termino.AddDays(1) };
    private readonly CenarioDasPresencas _presencas = new();
    private readonly SessaoAgendada _sessao;
    private readonly ParticipantePedido _pessoa;

    public RemarcacaoDeQuemFaltouNaGravacaoTests() => (_sessao, _pessoa) = Agenda.NovaSessao();

    private CenarioDaAgendaDeTeste Agenda => _presencas.Agenda;

    [Fact]
    public async Task Handle_FaltaVigente_RecusaAgendarIncluirEAlterar()
    {
        SessaoAgendada destino = Agenda.NovaSessao(OutroDia).Sessao;
        await RegistrarFaltaAsync();

        await ConferirSemGravarAsync(Agenda, await Agenda.AgendarAsync(OutroDia, _pessoa), (CampoDaPessoa, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
        await ConferirSemGravarAsync(Agenda, await Agenda.IncluirAsync(destino, _pessoa), (CampoDaPessoa, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
        await ConferirSemGravarAsync(Agenda, await Agenda.AlterarAsync(_sessao, OutroDia with { Termino = OutroDia.Inicio }),
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido), (null, SessaoDaBancaErrorCodes.RemarcacaoImpedida));
    }

    [Fact]
    public async Task Handle_FaltaCorrigidaParaPresente_AceitaARemarcacaoComOMotivo()
    {
        await RegistrarFaltaAsync();
        Agenda.EntrarPor(CenarioDasPresencas.Registrar);
        (await _presencas.CorrigirAsync(_sessao, CenarioDasPresencas.Presente(_pessoa.ParticipacaoAnteriorId))).IsSuccess.Should().BeTrue();
        Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);

        Agenda.MotivoDaRemarcacao = "Motivo de teste";
        (await Agenda.AlterarAsync(_sessao, OutroDia)).IsSuccess.Should().BeTrue();
        // A alteração deixa o registro anterior só como histórico, e o pedido seguinte já não remarca ninguém com registro.
        Agenda.MotivoDaRemarcacao = null;
        (await Agenda.AgendarAsync(OutroDia with { Inicio = OutroDia.Inicio!.Value.AddHours(2), Termino = OutroDia.Termino!.Value.AddHours(2) }, _pessoa))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A falta é lida depois do último bloqueio, e não no preparo do pedido")]
    public async Task Handle_Alterar_LeAFaltaDepoisDosBloqueios()
    {
        Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);

        await Agenda.AlterarAsync(_sessao, OutroDia);

        Received.InOrder(() =>
        {
            _ = Agenda.Agenda.TravarSessoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Agenda.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = Agenda.Agenda.ListarRegistrosDaSessaoAsync(_sessao.Id, Arg.Any<CancellationToken>());
        });
    }

    /// <summary>A banca registra a falta, a sessão termina e a unidade volta a agendar.</summary>
    private async Task RegistrarFaltaAsync()
    {
        (await _presencas.RegistrarAsync(_sessao, _presencas.Falta(_pessoa.ParticipacaoAnteriorId))).IsSuccess.Should().BeTrue();
        Agenda.PassarOTempoAte(Termino.AddMinutes(1));
        Agenda.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);
        Agenda.Unidade.ClearReceivedCalls();
    }
}
