namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using static RegrasEVotosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Qual voto desempata quando a contagem recebe o voto de qualidade ou não há quem exerça a presidência.</summary>
public sealed class VotoDeDesempateNaContagemTests
{
    [Fact(DisplayName = "O voto de qualidade desempata, ainda que haja voto da presidência")]
    public void Empate_OVotoDeQualidadeVenceODaPresidencia()
    {
        VotoDoTitular presidencia = new(Guid.CreateVersion7(), FuncaoNaBanca.Presidencia, Favoravel);
        VotoDoTitular vice = new(Guid.CreateVersion7(), FuncaoNaBanca.VicePresidencia, Desfavoravel, DeQualidade: true);

        ContagemDosVotos.Apurar(ComVicePresidencia(3), [presidencia, vice], presidencia.DesignacaoDoTitularId)
            .Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "Sem quem exerça a presidência, o voto do vice não desempata")]
    public void Empate_SemQuemExercaAPresidencia_FaltaOVotoQueDesempata() =>
        ContagemDosVotos.Apurar(ComVicePresidencia(3), Votos("VF D"), designacaoDeQuemExerceAPresidenciaId: null)
            .Should().Be(new FaltaVotoDaPresidencia());
}
