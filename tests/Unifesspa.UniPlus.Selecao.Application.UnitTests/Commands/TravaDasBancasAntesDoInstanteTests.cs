namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

public sealed class TravaDasBancasAntesDoInstanteTests
{
    [Fact]
    public async Task Handle_BancaRetirada_TravaUmaVezAntesDeLerOInstante()
    {
        CenarioDaTravaDasBancasNaRetificacao cenario = new();
        Guid banca = cenario.BancaId;
        await cenario.RetificarAsync(retirar: true);
        cenario.Ordem.Should().NotBeEmpty().And.HaveElementAt(0, "trava");
        cenario.Ordem.Should().Contain("instante");
        await cenario.Composicao.Received(1).TravarParaRetiradaAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(banca)), Arg.Any<CancellationToken>());
        await cenario.Composicao.Received(1).TravarParaRetiradaAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }
}
