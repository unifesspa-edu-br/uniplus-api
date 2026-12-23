namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class ClassificacaoDefinitivaSemCalculoLigadoTests
{
    [Fact(DisplayName = "Sem ato ligado a um cálculo, não há resultado definitivo de onde convocar")]
    public async Task Ler_QualquerProcesso_SemDefinitivo()
    {
        DefinitivoPublicado definitivo = await new ClassificacaoDefinitivaSemCalculoLigado()
            .LerAsync(Guid.CreateVersion7(), CancellationToken.None);

        definitivo.Should().Be(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));
    }
}
