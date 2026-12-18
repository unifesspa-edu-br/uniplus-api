namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ComparacaoDoParecerTests
{
    [Theory]
    [InlineData("texto", "texto", true)]
    [InlineData("  texto  ", "texto", true)]
    [InlineData("outro", "texto", false)]
    [InlineData(null, "texto", false)]
    [InlineData("texto", null, false)]
    [InlineData(null, null, true)]
    public async Task EhRepeticaoAsync_TextosComparados_RetornaIgualdade(string? novo, string? anterior, bool esperado)
    {
        ICifradorDeTextoSensivel cifrador = Substitute.For<ICifradorDeTextoSensivel>();
        TextoSensivelCifrado? cifra = anterior is null ? null : TextoSensivelCifrado.Reidratar([1]);
        if (cifra is not null)
            cifrador.DecifrarAsync(cifra, Arg.Any<CancellationToken>()).Returns(TextoSensivel.Criar(anterior));
        Guid motivo = Guid.NewGuid();
        DecisaoVigenteDaInscricao vigente = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, motivo, cifra, default);
        bool resultado = await new ComparacaoDoParecer(cifrador).EhRepeticaoAsync(vigente.Resultado, motivo,
            novo is null ? null : TextoSensivel.Criar(novo), vigente, CancellationToken.None);
        resultado.Should().Be(esperado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EhRepeticaoAsync_ResultadoOuMotivoDiferente_NaoDecifra(bool mudaResultado)
    {
        ICifradorDeTextoSensivel cifrador = Substitute.For<ICifradorDeTextoSensivel>();
        Guid motivo = Guid.NewGuid();
        DecisaoVigenteDaInscricao vigente = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, motivo, TextoSensivelCifrado.Reidratar([1]), default);
        bool resultado = await new ComparacaoDoParecer(cifrador).EhRepeticaoAsync(
            mudaResultado ? ResultadoDaDecisaoDaHomologacao.Deferida : vigente.Resultado,
            mudaResultado ? motivo : Guid.NewGuid(), TextoSensivel.Criar("texto"), vigente, CancellationToken.None);
        resultado.Should().BeFalse();
        await cifrador.DidNotReceive().DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EhRepeticaoAsync_SemVigente_RetornaFalso()
    {
        ICifradorDeTextoSensivel cifrador = Substitute.For<ICifradorDeTextoSensivel>();
        (await new ComparacaoDoParecer(cifrador).EhRepeticaoAsync(ResultadoDaDecisaoDaHomologacao.Deferida, Guid.NewGuid(), null, null, CancellationToken.None)).Should().BeFalse();
    }
}
