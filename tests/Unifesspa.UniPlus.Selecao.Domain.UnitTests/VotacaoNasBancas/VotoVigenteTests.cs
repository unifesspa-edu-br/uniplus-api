namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

public sealed class VotoVigenteTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    [Fact]
    public void Entre_SemVoto_Nenhum() => _teste.VotosVigentes().Should().BeEmpty();

    [Fact]
    public void Entre_VotacaoAberta_OVotoVale()
    {
        _teste.Votar(_teste.Presidencia);

        _teste.VotosVigentes().Should().ContainSingle();
    }

    [Fact]
    public void Entre_EmpateQueMandaVotarDeNovo_OsVotosDaAnteriorContinuamValendo()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(AvaliacaoEmVotacaoDeTeste.QuatroVotamComNovaVotacao);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, AvaliacaoEmVotacaoDeTeste.Informado("DESFAVORAVEL"));
        teste.Votar(teste.OutrosIntegrantes[0], AvaliacaoEmVotacaoDeTeste.Informado("DESFAVORAVEL"));

        teste.VotosVigentes().Should().HaveCount(4);
    }

    [Fact]
    public void Entre_VotacaoDevolvida_OsVotosDelaDeixamDeValer() =>
        _teste.Decidida().Devolvida().VotosVigentes().Should().BeEmpty();

    [Fact]
    public void Entre_VotoDepoisDaDevolucao_SoONovoVale()
    {
        _teste.Decidida().Devolvida().Votar(_teste.Presidencia);

        _teste.VotosVigentes().Should().ContainSingle().Which.NumeroDaVotacao.Should().Be(2);
    }
}
