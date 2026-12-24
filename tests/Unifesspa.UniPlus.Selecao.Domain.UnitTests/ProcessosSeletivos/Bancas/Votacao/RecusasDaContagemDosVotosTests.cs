namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;

/// <summary>Chamar a contagem com o que ela não atende é erro de programação, e não recusa de negócio.</summary>
public sealed class RecusasDaContagemDosVotosTests
{
    [Fact]
    public void Apurar_AtoIndividualSemVotacao_Recusa() =>
        DeveRecusar(Criar(ModoDeDeliberacao.AtoIndividual, 3, new(null, null, null, null, null)), "PF F");

    [Theory]
    [InlineData("PF F F F")]
    [InlineData("PF PF")]
    public void Apurar_VotosQueABancaNaoPodeTer_Recusa(string votos) =>
        DeveRecusar(Regra(3, 2, CriterioDeVotacao.MaioriaSimples), votos);

    [Fact]
    public void Apurar_VotoSemADesignacaoDoTitular_Recusa() =>
        DeveRecusar([Votos("F").Single() with { DesignacaoDoTitularId = Guid.Empty }]);

    [Fact]
    public void Apurar_DoisVotosDoMesmoTitular_Recusa()
    {
        VotoDoTitular voto = Votos("F").Single();

        DeveRecusar([voto, voto with { Sentido = SentidoDoMotivo.Desfavoravel }]);
    }

    [Fact]
    public void Apurar_VotoSemSentidoValido_Recusa() => DeveRecusar([Votos("F").Single() with { Sentido = default }]);

    [Fact]
    public void Apurar_VotoSemFuncaoValida_Recusa() => DeveRecusar([Votos("F").Single() with { Funcao = default }]);

    private static void DeveRecusar(RegraDeDeliberacao regra, string votos) =>
        FluentActions.Invoking(() => Apurar(regra, votos)).Should().Throw<ArgumentException>();

    private static void DeveRecusar(IReadOnlyCollection<VotoDoTitular> votos) =>
        FluentActions.Invoking(() => ContagemDosVotos.Apurar(Regra(3, 2, CriterioDeVotacao.MaioriaSimples), votos, Guid.CreateVersion7()))
            .Should().Throw<ArgumentException>();
}
