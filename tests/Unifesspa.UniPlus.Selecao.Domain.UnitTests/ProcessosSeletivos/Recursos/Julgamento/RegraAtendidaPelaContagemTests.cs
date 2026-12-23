namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static RegrasEVotosDeTeste;

/// <summary>As regras de deliberação com que uma banca pode votar o recurso pelo sistema.</summary>
public sealed class RegraAtendidaPelaContagemTests
{
    private static readonly DeclaracaoDaVotacao SemVotacao = new(null, null, null, null, null);

    [Theory]
    [InlineData(CriterioDeVotacao.MaioriaSimples)]
    [InlineData(CriterioDeVotacao.MaioriaAbsoluta)]
    public void Atende_VotacaoPorMaioria(CriterioDeVotacao criterio) =>
        ContagemDosVotos.Atende(Regra(3, 2, criterio)).Should().BeTrue();

    [Fact]
    public void Atende_NovaVotacaoNoEmpate() => ContagemDosVotos.Atende(JulgamentoDeTeste.TodosVotamComNovaVotacao).Should().BeTrue();

    [Fact]
    public void Atende_AtoIndividualComVotacaoDoRecurso() =>
        ContagemDosVotos.Atende(Regra(3, 2, CriterioDeVotacao.MaioriaSimples, modo: ModoDeDeliberacao.AtoIndividual)).Should().BeTrue();

    [Fact]
    public void NaoAtende_AtoIndividualSemVotacao() =>
        ContagemDosVotos.Atende(Criar(ModoDeDeliberacao.AtoIndividual, 3, SemVotacao)).Should().BeFalse();

    [Fact]
    public void NaoAtende_Unanimidade() => ContagemDosVotos.Atende(Criar(ModoDeDeliberacao.ColegiadaComVotacao, 3, new(
        2, CriterioDeVotacao.Unanimidade.Codigo(), null, EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(),
        ResultadoSemUnanimidade.Desfavoravel.Codigo()))).Should().BeFalse();

    [Fact]
    public void NaoAtende_SemNumeroFixoDeIntegrantes() => ContagemDosVotos.Atende(RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.AtoIndividual.Codigo(), null, 1, SemVotacao, new(2, 3), true)).Value!).Should().BeFalse();
}
