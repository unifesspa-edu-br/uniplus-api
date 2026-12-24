namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>
/// O vice substitui a presidência do dia 3 ao 6 e vota pelo próprio lugar. Desempata o primeiro voto dado por quem exercia a
/// presidência, ainda que outra pessoa a exerça na contagem.
/// </summary>
public sealed class VotoDeQualidadeDepoisDaVoltaDaTitularTests
{
    private const int DiaAntesDaSubstituicao = 2;
    private const int DiaDaSubstituicao = 4;
    private const int DiaDaVoltaDaTitular = 7;

    private static VotacaoDeTeste ComSubstituicao(RegraDeDeliberacao? regra = null)
    {
        VotacaoDeTeste teste = new(regra);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        return teste;
    }

    [Theory(DisplayName = "Depois que a titular volta sem ter votado, no empate prevalece o voto que o vice deu na substituição")]
    [InlineData(Favoravel, Desfavoravel)]
    [InlineData(Desfavoravel, Favoravel)]
    public void TitularVoltaSemVotar_PrevaleceOVotoDoVice(SentidoDoMotivo doVice, SentidoDoMotivo doIntegrante)
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, doVice, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, doIntegrante, DiaDaSubstituicao);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(doVice) { PorDesempate = true });
    }

    [Fact(DisplayName = "O voto da titular que volta depois do voto do vice conta, e quem desempata continua sendo o vice")]
    public void TitularVoltaEVota_OViceContinuaDesempatando()
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "vice", Favoravel), (teste.Presidencia.Id, "presidencia", Desfavoravel)]);
        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Favoravel) { PorDesempate = true });
    }

    [Theory(DisplayName = "A titular que votou antes da substituição desempata, durante a substituição e depois dela")]
    [InlineData(DiaDaSubstituicao)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void TitularVotouAntes_ElaDesempata(int diaDaContagem)
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Presidencia, Desfavoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);

        teste.Contar(teste.Vice, diaDaContagem).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "A titular que votou antes da substituição e muda o voto na volta continua desempatando")]
    public void TitularVotouAntesEMudaOVoto_ElaDesempata()
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Presidencia, Favoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Theory(DisplayName = "O voto que o vice deu fora da substituição não desempata depois que a titular volta")]
    [InlineData(DiaAntesDaSubstituicao)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void ViceVotouForaDaSubstituicao_NaoDesempata(int diaDoVoto)
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, Favoravel, diaDoVoto);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaVoltaDaTitular);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new FaltaVotoDaPresidencia());
    }

    [Fact(DisplayName = "Enquanto o vice substitui a presidência, desempata também o voto que ele deu antes de assumir")]
    public void ViceVotouAntesDeAssumir_DesempataDuranteASubstituicao()
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, Favoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Favoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "O voto dado antes de a substituição ser registrada não desempata, ainda que o período dela comece antes do voto")]
    public void SubstituicaoRegistradaDepoisDoVoto_NaoDesempata()
    {
        VotacaoDeTeste teste = new();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6, registradaNoDia: 5);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new FaltaVotoDaPresidencia());
    }

    [Fact(DisplayName = "Com a titular de volta, o vice não muda o voto que desempata")]
    public void TitularVolta_OViceNaoMudaOVoto()
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);

        teste.LugarDe(teste.Vice, DiaDaVoltaDaTitular).Should().BeNull();
        teste.VotosQueContam.Should().Equal((teste.Vice.Id, "vice", Favoravel));
    }

    [Fact(DisplayName = "O vice muda o voto durante a substituição, e o último é o que desempata depois da volta da titular")]
    public void ViceMudaOVotoDuranteASubstituicao_OUltimoDesempata()
    {
        VotacaoDeTeste teste = ComSubstituicao();
        teste.Votar(teste.Vice, Desfavoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaSubstituicao);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Favoravel) { PorDesempate = true });
    }

    [Theory(DisplayName = "O vice cujo voto não desempata pode mudá-lo depois da volta da titular")]
    [InlineData(true)]
    [InlineData(false)]
    public void VotoDoViceNaoDesempata_ElePodeMudar(bool titularVotouAntes)
    {
        VotacaoDeTeste teste = ComSubstituicao();
        if (titularVotouAntes) { teste.Votar(teste.Presidencia, Desfavoravel, DiaAntesDaSubstituicao); }
        teste.Votar(teste.Vice, Favoravel, titularVotouAntes ? DiaDaSubstituicao : DiaAntesDaSubstituicao);

        teste.Votar(teste.Vice, Desfavoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().Contain((teste.Vice.Id, "vice", Desfavoravel));
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a contagem espera o voto da titular que voltou")]
    public void TodosOsTitulares_EsperaOVotoDaTitular()
    {
        VotacaoDeTeste teste = ComSubstituicao(VotacaoDeTeste.TodosVotam);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaVoltaDaTitular);
        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new FaltamVotos(1));

        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Desfavoravel));
    }
}
