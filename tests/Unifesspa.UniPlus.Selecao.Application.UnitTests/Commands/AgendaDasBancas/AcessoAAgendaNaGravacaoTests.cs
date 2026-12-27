namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.ConferenciaDaAgendaDeTeste;

/// <summary>O acesso que a rota deu, conferido de novo com os bloqueios tomados, em cada operação que grava.</summary>
public sealed class AcessoAAgendaNaGravacaoTests
{
    private static readonly PermissaoSelecao Conduzir = PermissaoSelecao.SessoesDaBancaConduzir;

    [Theory]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_PermissaoDeAgendarRetiradaSobTrava_Recusa(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.Perder(PermissaoSelecao.SessoesDaBancaAgendar);
        Result<SessaoDaBancaGravadaDto> resultado = await PedirAsync(cenario, operacao);

        await ConferirSemGravarAsync(cenario, resultado, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        resultado.Errors.Single().Error.Message.Should().Be("O seu acesso a esta banca mudou antes de a operação ser registrada.");
    }

    public enum Operacao
    {
        Agendar,
        Alterar,
        Incluir,
    }

    [Theory]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_QuemAindaConduz_Grava(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EntrarPor(Conduzir);

        await PedirAsync(cenario, operacao);

        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A condução que terminou depois do acesso recusa sozinha, antes da configuração que também mudou")]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_DesignacaoEncerradaNaEspera_RecusaSoIsso(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EntrarPor(Conduzir);
        cenario.Perder(Conduzir);
        cenario.EntrarEmVigorOutraVersao();

        await ConferirSemGravarAsync(cenario, await PedirAsync(cenario, operacao), (null, AtoDaBancaErrorCodes.DesignacaoMudou));
    }

    [Fact(DisplayName = "O acesso dado por outra designação é conferido com a permissão que o deu, e não com a de conduzir")]
    public async Task Handle_AcessoPorOutraDesignacaoPerdida_Recusa()
    {
        PermissaoSelecao consultar = PermissaoSelecao.SessoesDaBancaConsultar;
        CenarioDaAgendaDeTeste cenario = new();
        cenario.Conceder(consultar);
        cenario.EntrarPor(consultar);
        cenario.Perder(consultar);

        await ConferirSemGravarAsync(cenario, await PedirAsync(cenario, Operacao.Incluir), (null, AtoDaBancaErrorCodes.DesignacaoMudou));
    }

    [Theory(DisplayName = "A banca encerrada não marca, não altera e não recebe pessoa")]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_BancaEncerrada_Recusa(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EncerrarABanca();

        await ConferirSemGravarAsync(cenario, await PedirAsync(cenario, operacao), (null, CadastroDaBancaErrorCodes.BancaEncerrada));
    }

    [Fact(DisplayName = "Condução, versão e encerramento: a primeira recusa interrompe as outras")]
    public async Task Handle_ConducaoVersaoEEncerramento_RecusaUmaDeCadaVezNaOrdem()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EntrarPor(Conduzir);
        cenario.EncerrarABanca();
        cenario.EntrarEmVigorOutraVersao();
        await ConferirSemGravarAsync(cenario, await PedirAsync(cenario, Operacao.Agendar), (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));

        cenario.Perder(Conduzir);
        await ConferirSemGravarAsync(cenario, await PedirAsync(cenario, Operacao.Agendar), (null, AtoDaBancaErrorCodes.DesignacaoMudou));
    }

    [Theory(DisplayName = "Quem agenda pela unidade grava mesmo quando a designação termina na espera")]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_AgendaComDesignacaoEncerradaNaEspera_Grava(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.Perder(PermissaoSelecao.SessoesDaBancaConsultar);

        (await PedirAsync(cenario, operacao)).IsSuccess.Should().BeTrue();
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Quem entrou pela unidade grava com a permissão de agendar conferida sob trava, sem conferir condução ou consulta")]
    [InlineData(Operacao.Agendar)]
    [InlineData(Operacao.Alterar)]
    [InlineData(Operacao.Incluir)]
    public async Task Handle_QuemEntrouPelaUnidade_ConfereAgendarSobTrava(Operacao operacao)
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.Perder(Conduzir);

        (await PedirAsync(cenario, operacao)).IsSuccess.Should().BeTrue();

        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await cenario.Verificador.Received(1).AvaliarAsync(PermissaoSelecao.SessoesDaBancaAgendar.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
        await cenario.Verificador.DidNotReceive().AvaliarAsync(Conduzir.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
        await cenario.Verificador.DidNotReceive().AvaliarAsync(PermissaoSelecao.SessoesDaBancaConsultar.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A condução é conferida depois do último bloqueio e antes da versão da configuração")]
    public async Task Handle_QuemConduz_ConfereDepoisDosBloqueios()
    {
        CenarioDaAgendaDeTeste cenario = new();
        cenario.EntrarPor(Conduzir);

        await PedirAsync(cenario, Operacao.Incluir);

        Received.InOrder(() =>
        {
            _ = cenario.Avaliacoes.TravarAsync(Arg.Any<IReadOnlyCollection<Guid>>(), cenario.Banca.BancaId, Arg.Any<CancellationToken>());
            _ = cenario.Verificador.AvaliarAsync(Conduzir.Requisito, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
            _ = cenario.Processos.ObterVersaoVigenteAsync(cenario.Banca.ProcessoSeletivoId, Instante, Arg.Any<CancellationToken>());
        });
    }

    private static Task<Result<SessaoDaBancaGravadaDto>> PedirAsync(CenarioDaAgendaDeTeste cenario, Operacao operacao)
    {
        ParticipantePedido pessoa = cenario.NovaPessoa();
        SessaoAgendada sessao = cenario.NovaSessao().Sessao;
        return operacao switch
        {
            Operacao.Agendar => cenario.AgendarAsync(Presencial, pessoa),
            Operacao.Alterar => cenario.AlterarAsync(sessao, Presencial with { Local = "Sala 9" }),
            _ => cenario.IncluirAsync(sessao, pessoa),
        };
    }
}
