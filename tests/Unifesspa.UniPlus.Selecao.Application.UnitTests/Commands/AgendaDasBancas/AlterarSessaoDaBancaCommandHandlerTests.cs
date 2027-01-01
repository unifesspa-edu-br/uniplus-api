namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

public sealed class AlterarSessaoDaBancaCommandHandlerTests
{
    private static readonly DadosDaSessaoNoPedido UmaHoraDepois = Presencial with { Inicio = Inicio.AddHours(1), Termino = Termino.AddHours(1) };

    [Fact]
    public async Task Handle_OutroHorario_GravaASessaoEComoElaEstava()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        AlteracaoDaSessao? alteracao = null;
        cenario.Agenda.Adicionar(Arg.Do<AlteracaoDaSessao>(gravada => alteracao = gravada));

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AlterarAsync(sessao, UmaHoraDepois);

        resultado.Value.Should().Be(new SessaoDaBancaGravadaDto(sessao.Id, 2));
        sessao.IniciaEm.Should().Be(Inicio.AddHours(1));
        (alteracao!.SessaoId, alteracao.Numero, alteracao.InicioAnterior, alteracao.AlteradaPorContaId, alteracao.AlteradaEm)
            .Should().Be((sessao.Id, 1, Inicio, Presidencia.ContaId, Instante));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Alteração da presencial sem local: vale o do cadastro da banca e, sem ele, o do edital")]
    [InlineData("Bloco do cadastro", "Bloco do cadastro")]
    [InlineData(null, LocalDoEdital)]
    public async Task Handle_SemLocal_GravaOLocalQueVale(string? doCadastro, string gravado)
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        cenario.CadastrarOLocal(doCadastro);

        (await cenario.AlterarAsync(sessao, UmaHoraDepois with { Local = null })).IsSuccess.Should().BeTrue();

        sessao.Local.Should().Be(gravado);
    }

    [Fact]
    public async Task Handle_Alteracao_BloqueiaBancaSessaoEAvaliacoesAntesDoRelogio()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;

        await cenario.AlterarAsync(sessao, UmaHoraDepois);

        Received.InOrder(() =>
        {
            TomarOsBloqueios(cenario, sessao);
            _ = cenario.Relogio.GetUtcNow();
            _ = cenario.Processos.ObterVersaoVigenteAsync(cenario.Banca.ProcessoSeletivoId, Instante, Arg.Any<CancellationToken>());
            _ = cenario.Agenda.ObterNaBancaAsync(sessao.Id, cenario.Banca.BancaId, Arg.Any<CancellationToken>());
        });
    }

    private static void TomarOsBloqueios(CenarioDaAgendaDeTeste cenario, SessaoAgendada sessao)
    {
        _ = cenario.Composicoes.TravarParaDecidirAsync(cenario.Banca.ProcessoSeletivoId, cenario.Banca.BancaId, Arg.Any<CancellationToken>());
        _ = cenario.Agenda.TravarSessoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == sessao.Id), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
        _ = cenario.Agenda.ListarAvaliacoesDaSessaoAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == sessao.Id), Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.TravarAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Versão vigente, existência da sessão e versão lida: a primeira recusa interrompe as outras")]
    public async Task Handle_VersaoSessaoEPrecondicao_RecusaUmaDeCadaVezNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        PrecondicaoIfMatch antiga = PrecondicaoIfMatch.DeTags(["\"9\""]);
        DadosDaSessaoNoPedido vazio = new(null, null, null);
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, vazio, antiga), (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));

        cenario.Agenda.ObterNaBancaAsync(sessao.Id, cenario.Banca.BancaId, Arg.Any<CancellationToken>()).Returns((SessaoAgendada?)null);
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, vazio, antiga), (null, SessaoDaBancaErrorCodes.NaoEncontrada));

        cenario.EntrarEmVigorOutraVersao();
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, vazio, antiga), (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
    }

    [Fact]
    public async Task Handle_TudoErradoComOsDadosMudando_DevolveASequenciaCompleta()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        DateTimeOffset antesDoDia = InstanteEmBelem.Em(2027, 2, 2, 9);

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(antesDoDia, antesDoDia, Local)),
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido));
    }

    [Fact]
    public async Task Handle_SemInicioNemTermino_RecusaElesEOLocalSemConferirOPeriodo()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(null, null, Local)),
            ("inicio", CodigosDeValidacao.Obrigatorio), ("termino", CodigosDeValidacao.Obrigatorio), ("local", SessaoDaBancaErrorCodes.AcessoInvalido));
    }

    [Fact]
    public async Task Handle_InicioPassadoSemTermino_SomaCamposNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(Instante.AddDays(-1), null, Local)),
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("termino", CodigosDeValidacao.Obrigatorio),
            ("local", SessaoDaBancaErrorCodes.AcessoInvalido));
    }

    [Fact]
    public async Task Handle_SemInicioComLocalEMotivoInvalidos_SomaCamposNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.MotivoDaRemarcacao = "motivo\0inválido";
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(null, Termino, Local)),
            ("inicio", CodigosDeValidacao.Obrigatorio), ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("motivoDaRemarcacao", CodigosDeValidacao.Formato));
    }

    [Fact]
    public async Task Handle_MotivoInvalidoEPrimeiroDia_SomaNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.MotivoDaRemarcacao = "motivo\0inválido";
        DateTimeOffset antesDoDia = InstanteEmBelem.Em(2027, 2, 2, 9);
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(antesDoDia, antesDoDia, Local)),
            ("termino", SessaoDaBancaErrorCodes.PeriodoInvalido), ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("motivoDaRemarcacao", CodigosDeValidacao.Formato), ("inicio", SessaoDaBancaErrorCodes.AntesDoDiaPermitido),
            ("motivoDaRemarcacao", SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido));
    }

    [Fact]
    public async Task Handle_MotivoInvalidoDuranteASessao_SomaCamposEEstado()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.PassarOTempoAte(Inicio);
        cenario.MotivoDaRemarcacao = "motivo\0inválido";
        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, new(Inicio, Termino.AddHours(1), Local)),
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), ("local", SessaoDaBancaErrorCodes.AcessoInvalido),
            ("motivoDaRemarcacao", CodigosDeValidacao.Formato), (null, SessaoDaBancaErrorCodes.JaIniciada),
            ("motivoDaRemarcacao", SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido));
    }

    [Fact]
    public async Task Handle_NadaMuda_Recusa()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, Videoconferencia), (null, SessaoDaBancaErrorCodes.SemAlteracao));
    }

    [Fact(DisplayName = "O momento é o de depois dos bloqueios: a sessão que começou na espera não muda")]
    public async Task Handle_SessaoEmAndamento_Recusa()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        cenario.PassarOTempoAte(Inicio);

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, Videoconferencia with { Termino = Termino.AddHours(1) }),
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public async Task Handle_SomenteLocalDuranteASessao_RecusaSemAcusarInicio()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        cenario.PassarOTempoAte(Inicio);

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, Presencial with { Local = "Outra sala" }),
            (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public async Task Handle_InicioAlteradoParaOPassadoDuranteASessao_SomaAsRecusas()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        cenario.PassarOTempoAte(Inicio);

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, Presencial with { Inicio = Inicio.AddDays(-1) }),
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada));
    }

    [Fact]
    public async Task Handle_PresencaDuranteASessaoSemMotivo_SomaEstadoEExigencia()
    {
        CenarioDasPresencas presencas = new();
        CenarioDaAgendaDeTeste cenario = presencas.Agenda;
        (SessaoAgendada sessao, ParticipantePedido pessoa) = cenario.NovaSessao();
        (await presencas.RegistrarAsync(sessao, CenarioDasPresencas.Presente(pessoa.ParticipacaoAnteriorId))).IsSuccess.Should().BeTrue();
        cenario.EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);
        cenario.Unidade.ClearReceivedCalls();

        await ConferirSemGravarAsync(cenario, await cenario.AlterarAsync(sessao, Presencial with { Termino = Termino.AddHours(1) }),
            ("inicio", SessaoDaBancaErrorCodes.PeriodoInvalido), (null, SessaoDaBancaErrorCodes.JaIniciada),
            ("motivoDaRemarcacao", SessaoDaBancaErrorCodes.MotivoDaRemarcacaoInvalido));
    }

    [Fact]
    public async Task Handle_OutraPessoaGravaAntes_DescartaERecusaAPrecondicao()
    {
        CenarioDaAgendaDeTeste cenario = new();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        cenario.FalharAoGravar(new DbUpdateConcurrencyException());

        Result<SessaoDaBancaGravadaDto> resultado = await cenario.AlterarAsync(sessao, UmaHoraDepois);

        resultado.Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoFalhou);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }
}
