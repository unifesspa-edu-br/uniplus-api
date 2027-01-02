namespace Unifesspa.UniPlus.Verificador.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine.ErrorHandling;

public sealed class PrazoDoPedidoDeVerificacaoTests
{
    [Fact(DisplayName = "Cada tentativa do pedido de verificação tem três minutos")]
    public async Task PedidoDeVerificacao_TemTresMinutosPorTentativa()
    {
        await using VerificadorComAntivirusSemResposta verificador = await VerificadorComAntivirusSemResposta.IniciarAsync();

        verificador.Cadeias.ChainFor<PedidoDeVerificacaoDeArquivo>()!.ExecutionTimeoutInSeconds.Should().Be(180);
    }

    [Fact(DisplayName = "O antivírus sem resposta é indisponibilidade e o pedido é tentado de novo")]
    public async Task AntivirusSemResposta_EIndisponibilidadeEOPedidoETentadoDeNovo()
    {
        // O prazo padrão igual ao do antivírus repete a produção sem o prazo próprio do pedido.
        await using VerificadorComAntivirusSemResposta verificador = await VerificadorComAntivirusSemResposta.IniciarAsync(
            prazoDoAntivirusEmSegundos: 1, prazoPadraoDoWolverine: TimeSpan.FromSeconds(1));

        await verificador.PublicarPedidoAsync();

        (await verificador.ProximaFalhaDoAntivirusAsync()).Should().BeOfType<ClamdIndisponivelException>();
        (await verificador.ProximaFalhaDoAntivirusAsync()).Should().BeOfType<ClamdIndisponivelException>();
    }

    [Fact(DisplayName = "O antivírus indisponível tem três novas tentativas antes de o pedido ir para a fila de erro")]
    public async Task AntivirusIndisponivel_TemTresNovasTentativasAntesDaFilaDeErro()
    {
        await using VerificadorComAntivirusSemResposta verificador = await VerificadorComAntivirusSemResposta.IniciarAsync();

        ClamdIndisponivelException falha = new("sem resposta");

        // Vale a primeira regra que reconhece a falha.
        FailureRule regra = verificador.Cadeias.Failures.First(regra => regra.Match.Matches(falha));

        ConfiguracaoDoWolverine.EsperasEntreTentativas.Should().HaveCount(3);
        regra.Select(static acao => acao.Describe()).Should().Equal(
        [
            .. ConfiguracaoDoWolverine.EsperasEntreTentativas.Select(static espera => $"Retry inline with a delay of {espera:c}"),
            "Move to error queue",
        ]);
    }

    [Fact(DisplayName = "A parada do serviço cancela o pedido em andamento, sem tratar o antivírus como indisponível")]
    public async Task ParadaDoServico_CancelaOPedidoEmAndamento()
    {
        await using VerificadorComAntivirusSemResposta verificador = await VerificadorComAntivirusSemResposta.IniciarAsync(
            prazoDoAntivirusEmSegundos: 60);
        await verificador.PublicarPedidoAsync();
        await verificador.EsperarChamadaAoAntivirusAsync();

        await verificador.PararAsync();

        (await verificador.ProximaFalhaDoAntivirusAsync()).Should().BeAssignableTo<OperationCanceledException>();
    }
}
