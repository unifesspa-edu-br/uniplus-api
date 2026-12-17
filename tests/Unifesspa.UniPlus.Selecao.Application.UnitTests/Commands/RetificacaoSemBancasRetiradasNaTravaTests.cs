namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class RetificacaoSemBancasRetiradasNaTravaTests
{
    [Fact]
    public async Task Handle_SemBancaRetirada_TravaListaVaziaESegue()
    {
        CenarioDaTravaDasBancasNaRetificacao cenario = new();
        Result<string> resposta = await cenario.RetificarAsync(retirar: false);
        await cenario.Composicao.Received(1).TravarParaRetiradaAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 0), Arg.Any<CancellationToken>());
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }
}
