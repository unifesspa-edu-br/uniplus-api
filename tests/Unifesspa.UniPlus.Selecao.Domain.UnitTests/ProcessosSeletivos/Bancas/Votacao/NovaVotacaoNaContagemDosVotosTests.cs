namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>A regra com desempate por nova votação conta como as outras e, sem maioria, pede outra votação.</summary>
public sealed class NovaVotacaoNaContagemDosVotosTests
{
    private static RegraDeDeliberacao ComNovaVotacao(int integrantes, CriterioDeVotacao criterio) => Criar(
        ModoDeDeliberacao.ColegiadaComVotacao, integrantes,
        new(2, criterio.Codigo(), DesempateDaVotacao.NovaVotacao.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null));

    [Fact]
    public void Apurar_ComMaioria_ApuraOSentido() =>
        Apurar(ComNovaVotacao(3, CriterioDeVotacao.MaioriaAbsoluta), "PF F D").Should().Be(new SentidoApurado(Favoravel));

    [Fact]
    public void Apurar_DoisVotosIguaisSemAPresidencia_ApuraOSentido() =>
        Apurar(ComNovaVotacao(3, CriterioDeVotacao.MaioriaSimples), "F F").Should().Be(new SentidoApurado(Favoravel));

    [Theory]
    [InlineData(3, CriterioDeVotacao.MaioriaSimples, "F D")]
    [InlineData(3, CriterioDeVotacao.MaioriaSimples, "PF D")]
    [InlineData(5, CriterioDeVotacao.MaioriaAbsoluta, "PF F D")]
    public void Apurar_SemMaioria_ExigeNovaVotacaoMesmoComOVotoDaPresidencia(int integrantes, CriterioDeVotacao criterio, string votos) =>
        Apurar(ComNovaVotacao(integrantes, criterio), votos).Should().Be(new ExigeNovaVotacao());
}
