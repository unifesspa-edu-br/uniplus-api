namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class AvaliacoesVigentesDaEtapaTests
{
    [Fact]
    public async Task ListarAsync_SemChaves_PreservaApuradasSemLerConflitos()
    {
        IAvaliacoesDaEtapaReader leitor = Substitute.For<IAvaliacoesDaEtapaReader>();
        ILeitorDosConflitosDoRetornoDoInep conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
        AvaliacaoVigente apurada = new(Guid.NewGuid(), Guid.NewGuid(), "A", EdicaoDoEnemDaNota.De("2024"), SituacaoDaAvaliacao.Apurada, null, []);
        leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new AvaliacoesDaEtapaLidas([apurada], []));
        (_, Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(Guid.NewGuid());
        AvaliacoesVigentesLidas resultado = await new AvaliacoesVigentesDaEtapa(leitor, conflitos).ListarAsync(configuracao, Guid.NewGuid(), Guid.NewGuid(), []);
        resultado.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(apurada);
        await conflitos.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default!, default);
    }
}
