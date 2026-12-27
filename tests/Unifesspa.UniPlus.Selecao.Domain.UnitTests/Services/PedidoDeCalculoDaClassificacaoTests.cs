namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class PedidoDeCalculoDaClassificacaoTests
{
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", CenarioDasEntradasDaClassificacao.Fator];
    private readonly CenarioDasEntradasDaClassificacao _cenario = new();

    [Fact(DisplayName = "A decisão de recurso por processar aparece entre as causas da recusa do pedido")]
    public async Task Handle_ComDecisaoPorProcessar_InformaACausa()
    {
        _cenario.CorrecoesPorAplicar = 2;
        Guid vigente = _cenario.Publicar(Coletados);
        Result<RegistroDaClassificacao> resultado = await _cenario.PedirCalculoAsync(
            vigente, Guid.CreateVersion7(), CenarioDasEntradasDaClassificacao.Envio.AddDays(30));
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Contain(CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar);
        _cenario.Calculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Se uma retificação passou a valer depois da decisão de acesso, o pedido é recusado sem conferir mais nada")]
    public async Task Handle_VersaoMudou_RecusaSemConferir()
    {
        Guid autorizada = _cenario.Publicar(Coletados);
        _cenario.Publicar(Coletados);

        Result<RegistroDaClassificacao> resultado = await _cenario.PedirCalculoAsync(
            autorizada, Guid.CreateVersion7(), CenarioDasEntradasDaClassificacao.Envio.AddDays(31));

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "As causas da configuração e do período voltam todas na mesma recusa, na ordem da conferência")]
    public async Task Handle_ComRecusas_DevolveTodas()
    {
        _cenario.RemanejaAntesDaSegundaOpcao = true;
        Guid vigente = _cenario.Publicar(Coletados);

        Result<RegistroDaClassificacao> resultado = await _cenario.PedirCalculoAsync(
            vigente, Guid.CreateVersion7(), CenarioDasEntradasDaClassificacao.Envio.AddDays(30));

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao,
            CalculoDaClassificacaoErrorCodes.RegraSemCalculo, NotasDoEnemErrorCodes.InscricoesEmAndamento,
            CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }
}
