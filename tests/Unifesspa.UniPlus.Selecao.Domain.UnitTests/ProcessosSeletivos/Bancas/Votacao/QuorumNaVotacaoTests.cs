namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>A votação só diz o resultado com o quórum, ainda que um lugar esteja sem quem vote por ele.</summary>
public sealed class QuorumNaVotacaoTests
{
    [Fact(DisplayName = "Com a presidência substituída, dois votos não completam o quórum de três; a titular que volta completa")]
    public void TodosOsTitulares_PresidenciaSubstituida_EsperaOQuorum()
    {
        VotacaoDeTeste teste = new(VotacaoDeTeste.TodosVotam);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 1, 5);
        teste.Votar(teste.Vice, Favoravel);
        teste.Votar(teste.Integrante, Favoravel);

        teste.Contar(teste.Vice).Should().Be(new FaltamVotos(1));

        teste.Votar(teste.Presidencia, Favoravel, dia: 6);

        teste.Contar(teste.Presidencia, dia: 6).Should().Be(new SentidoApurado(Favoravel));
    }
}
