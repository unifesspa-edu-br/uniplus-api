namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;

/// <summary>As regras de deliberação com que uma banca pode votar pelo sistema.</summary>
public sealed class RegraAtendidaPelaContagemTests
{
    private static readonly DeclaracaoDaVotacao SemVotacao = new(null, null, null, null, null);

    [Theory]
    [InlineData(CriterioDeVotacao.MaioriaSimples)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta)]
    public void Atende_VotacaoPorMaioria(CriterioDeVotacao criterio) =>
        ContagemDosVotos.Atende(Regra(3, 2, criterio)).Should().BeTrue();

    [Fact]
    public void Atende_NovaVotacaoNoEmpate() => ContagemDosVotos.Atende(TodosVotamComNovaVotacao).Should().BeTrue();

    [Fact]
    public void Atende_AtoIndividualComVotacaoDoRecurso() =>
        ContagemDosVotos.Atende(Regra(3, 2, CriterioDeVotacao.MaioriaSimples, modo: ModoDeDeliberacao.AtoIndividual)).Should().BeTrue();

    [Fact]
    public void NaoAtende_AtoIndividualSemVotacao() =>
        ContagemDosVotos.Atende(Criar(ModoDeDeliberacao.AtoIndividual, 3, SemVotacao)).Should().BeFalse();

    [Theory]
    [InlineData(3, ResultadoSemUnanimidade.NovaVotacao)]
    [InlineData(1, null)]
    public void Atende_VotacaoPorUnanimidade(int integrantes, ResultadoSemUnanimidade? semUnanimidade) =>
        ContagemDosVotos.Atende(PorUnanimidade(integrantes, 1, semUnanimidade)).Should().BeTrue();

    [Fact]
    public void NaoAtende_SemNumeroFixoDeIntegrantes() => ContagemDosVotos.Atende(RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.AtoIndividual.Codigo(), null, 1, SemVotacao, new(2, 3), true)).Value!).Should().BeFalse();
}
