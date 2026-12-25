namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;

public sealed class ContagemDosVotosTests
{
    // A banca de recurso do resultado final: 3 integrantes, quórum 2, maioria simples.
    private static readonly RegraDeDeliberacao BancaDeRecurso = Regra(3, 2, CriterioDeVotacao.MaioriaSimples);

    [Theory]
    [InlineData("", 2)]
    [InlineData("PF", 1)]
    [InlineData("D", 1)]
    public void Apurar_AbaixoDoQuorum_DizQuantosVotosFaltam(string votos, int faltam) =>
        Apurar(BancaDeRecurso, votos).Should().Be(new FaltamVotos(faltam));

    [Theory]
    [InlineData("PF F", SentidoDoMotivo.Favoravel)]
    [InlineData("PD D", SentidoDoMotivo.Desfavoravel)]
    [InlineData("PF F F", SentidoDoMotivo.Favoravel)]
    [InlineData("PF D D", SentidoDoMotivo.Desfavoravel)]
    [InlineData("PD F F", SentidoDoMotivo.Favoravel)]
    public void Apurar_MaioriaSimples_VenceOSentidoComMaisVotos(string votos, SentidoDoMotivo vencedor) =>
        Apurar(BancaDeRecurso, votos).Should().Be(new SentidoApurado(vencedor));

    [Theory]
    [InlineData("PF D", SentidoDoMotivo.Favoravel)]
    [InlineData("PD F", SentidoDoMotivo.Desfavoravel)]
    public void Apurar_EmpateComVotoDaPresidencia_PrevaleceOSentidoDela(string votos, SentidoDoMotivo vencedor) =>
        Apurar(BancaDeRecurso, votos).Should().Be(new SentidoApurado(vencedor) { PorDesempate = true });

    [Theory]
    [InlineData(3, "F F")]
    [InlineData(3, "D D")]
    [InlineData(3, "F D")]
    [InlineData(5, "F F F F")]
    [InlineData(5, "F F D D")]
    public void Apurar_QuantidadeParSemVotoDaPresidencia_EsperaOVotoDela(int integrantes, string votos) =>
        Apurar(Regra(integrantes, 2, CriterioDeVotacao.MaioriaSimples), votos).Should().Be(new FaltaVotoDaPresidencia());

    [Fact]
    public void Apurar_EmpateDeDoisADoisEmBancaDeQuatro_PrevaleceOVotoDaPresidencia() =>
        Apurar(Regra(4, 3, CriterioDeVotacao.MaioriaSimples), "PD F F D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel) { PorDesempate = true });

    [Theory]
    [InlineData(5, "PD F F F", SentidoDoMotivo.Favoravel, false)]
    [InlineData(5, "PF D D D", SentidoDoMotivo.Desfavoravel, false)]
    [InlineData(4, "PF F D D", SentidoDoMotivo.Favoravel, true)]
    public void Apurar_MaioriaAbsoluta_ExigeMaisDaMetadeDosIntegrantesOuOVotoDaPresidencia(
        int integrantes, string votos, SentidoDoMotivo vencedor, bool porDesempate) =>
        Apurar(Regra(integrantes, 3, CriterioDeVotacao.MaioriaAbsoluta), votos)
            .Should().Be(new SentidoApurado(vencedor) { PorDesempate = porDesempate });

    // Sem empate e sem a maioria exigida, a presidência decide mesmo do lado com menos votos.
    [Theory]
    [InlineData("PD F F", SentidoDoMotivo.Desfavoravel)]
    [InlineData("PF D D", SentidoDoMotivo.Favoravel)]
    [InlineData("PF F D", SentidoDoMotivo.Favoravel)]
    public void Apurar_MaioriaAbsolutaNaoAtingidaSemEmpate_PrevaleceOVotoDaPresidencia(string votos, SentidoDoMotivo vencedor) =>
        Apurar(Regra(5, 3, CriterioDeVotacao.MaioriaAbsoluta), votos).Should().Be(new SentidoApurado(vencedor) { PorDesempate = true });

    [Theory]
    [InlineData("F F D")]
    [InlineData("F F F")]
    [InlineData("F F F F")]
    public void Apurar_MaioriaAbsolutaAteODobroDaMetadeSemVotoDaPresidencia_EsperaOVotoDela(string votos) =>
        Apurar(Regra(5, 3, CriterioDeVotacao.MaioriaAbsoluta), votos).Should().Be(new FaltaVotoDaPresidencia());

    [Theory]
    [InlineData("PF F")]
    [InlineData("F D")]
    public void Apurar_TodosOsTitularesSemTodosOsVotos_DizQueFaltaVoto(string votos) =>
        Apurar(TodosOsTitulares(3), votos).Should().Be(new FaltamVotos(1));

    [Fact]
    public void Apurar_TodosOsTitularesComTodosOsVotos_Apura() =>
        Apurar(TodosOsTitulares(3), "PF D D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel));

    [Theory]
    [InlineData(CriterioDeVotacao.MaioriaSimples)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta)]
    public void Apurar_BancaDeUmIntegrante_DecideNoVotoUnico(CriterioDeVotacao criterio) =>
        Apurar(Regra(1, 1, criterio), "PD")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel));

    [Fact]
    public void Apurar_AtoIndividualComVotacaoDoRecurso_ContaOsVotos() =>
        Apurar(Regra(3, 2, CriterioDeVotacao.MaioriaSimples, modo: ModoDeDeliberacao.AtoIndividual), "PF F")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel));

    [Fact]
    public void Apurar_VotoDaViceEmBancaQueAAdmite_ContaComoOsDemais() =>
        Apurar(ComVicePresidencia(3), "PF VD D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Desfavoravel));

    [Fact]
    public void Apurar_PresidenciaSemVotoComMaioriaFormada_Apura() =>
        Apurar(Regra(5, 3, CriterioDeVotacao.MaioriaSimples), "F F D")
            .Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel));

    [Fact]
    public void Apurar_TodosVotaramSemAPresidenciaComMaioria_Apura() =>
        Apurar(BancaDeRecurso, "F F F").Should().Be(new SentidoApurado(SentidoDoMotivo.Favoravel));

    [Fact]
    public void Apurar_OrdemDosVotos_NaoAlteraOResultado() =>
        Apurar(BancaDeRecurso, "D PF")
            .Should().Be(Apurar(BancaDeRecurso, "PF D"));
}
