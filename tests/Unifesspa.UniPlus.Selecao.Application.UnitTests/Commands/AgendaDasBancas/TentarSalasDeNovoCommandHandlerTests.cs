namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class TentarSalasDeNovoCommandHandlerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ComSalaNaoCriada_PublicaMesmoDuranteASessao(bool emAndamento)
    {
        CenarioDaAgendaDeTeste cenario = Criar();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        sessao.Salas!.Entrevista.FalhaDefinitiva(DateTimeOffset.UnixEpoch);
        if (emAndamento) cenario.PassarOTempoAte(Inicio.AddMinutes(1));
        (Result<SessaoDaBancaGravadaDto> resposta, IEnumerable<object> mensagens) = await PedirAsync(cenario, sessao);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.OfType<AtualizarSalasDaSessao>().Should().ContainSingle(p => p.SessaoId == sessao.Id);
    }

    [Fact]
    public async Task Handle_SemSalas_NaoPublica()
    {
        CenarioDaAgendaDeTeste cenario = Criar();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        (Result<SessaoDaBancaGravadaDto> resposta, IEnumerable<object> mensagens) = await PedirAsync(cenario, sessao);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_SalasSemNecessidade_NaoPublica()
    {
        CenarioDaAgendaDeTeste cenario = Criar();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        (Result<SessaoDaBancaGravadaDto> resposta, IEnumerable<object> mensagens) = await PedirAsync(cenario, sessao);
        resposta.IsSuccess.Should().BeTrue();
        mensagens.Should().BeEmpty();
        sessao.Salas!.Revisao.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SemPermissao_Recusa()
    {
        CenarioDaAgendaDeTeste cenario = Criar();
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.Perder(PermissaoSelecao.SessoesDaBancaConduzir);
        (Result<SessaoDaBancaGravadaDto> resposta, IEnumerable<object> mensagens) = await PedirAsync(cenario, sessao);
        resposta.IsFailure.Should().BeTrue();
        mensagens.Should().BeEmpty();
    }

    private static CenarioDaAgendaDeTeste Criar()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        cenario.EntrarPor(PermissaoSelecao.SessoesDaBancaConduzir);
        return cenario;
    }

    private static Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> PedirAsync(
        CenarioDaAgendaDeTeste cenario, SessaoAgendada sessao) => TentarSalasDeNovoCommandHandler.Handle(
            new(cenario.Alvo(sessao)), cenario.Travas(), new(cenario.SobTrava(), cenario.Agenda), new(cenario.Unidade),
            cenario.Autoria(), CancellationToken.None);
}
