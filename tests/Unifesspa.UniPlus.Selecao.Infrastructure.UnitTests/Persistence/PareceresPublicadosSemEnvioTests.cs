namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

public sealed class PareceresPublicadosSemEnvioTests
{
    [Fact]
    public async Task ListarAsync_SemEnvio_DevolveOrigemSemBancaNemMotivos()
    {
        Guid atoId = Guid.NewGuid(), inscricaoId = Guid.NewGuid();
        ResultadoPublicadoDaAvaliacao linha = new(atoId, inscricaoId, OrigemDoResultadoDaAvaliacao.SemEnvio, null);
        PareceresPublicadosDaInscricao leitor = new(Substitute.For<IAvaliacoesDaConvocacaoRepository>(),
            Substitute.For<ICifradorDoParecer>(), Substitute.For<IAgendaDasBancasRepository>());

        IReadOnlyList<ParecerPublicadoDaInscricao> lidos = await leitor.ListarAsync([linha], CancellationToken.None);

        lidos.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ParecerPublicadoDaInscricao(null, false, [], OrigemDoResultadoDaAvaliacao.SemEnvio));
    }
}
