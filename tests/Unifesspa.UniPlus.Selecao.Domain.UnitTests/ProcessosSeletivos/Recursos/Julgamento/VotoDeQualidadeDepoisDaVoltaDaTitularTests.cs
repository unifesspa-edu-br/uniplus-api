namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>
/// O vice substitui a presidência do dia 3 ao 6 e vota pelo próprio lugar. Desempata o primeiro voto dado por quem exercia a
/// presidência, ainda que outra pessoa a exerça no encerramento.
/// </summary>
public sealed class VotoDeQualidadeDepoisDaVoltaDaTitularTests
{
    private const int DiaAntesDaSubstituicao = 2;
    private const int DiaDaSubstituicao = 4;
    private const int DiaDaVoltaDaTitular = 7;

    private static JulgamentoDeTeste ComSubstituicao(RegraDeDeliberacao? regra = null)
    {
        JulgamentoDeTeste teste = new(regra);
        teste.Propor();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        return teste;
    }

    private static void Votar(JulgamentoDeTeste teste, DesignacaoNaBanca quem, SentidoDoMotivo sentido, int dia) =>
        teste.Votar(quem, sentido, dia).IsSuccess.Should().BeTrue();

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Theory(DisplayName = "A titular que volta sem ter votado encerra, e no empate prevalece o voto que o vice deu na substituição")]
    [InlineData(Favoravel, Desfavoravel)]
    [InlineData(Desfavoravel, Favoravel)]
    public void TitularVoltaSemVotar_PrevaleceOVotoDoVice(SentidoDoMotivo doVice, SentidoDoMotivo doIntegrante)
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, doVice, DiaDaSubstituicao);
        Votar(teste, teste.Integrante, doIntegrante, DiaDaSubstituicao);

        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!;

        (votacao.SentidoApurado, votacao.Favoraveis, votacao.Desfavoraveis, votacao.Ausentes).Should().Be((doVice, 1, 1, 1));
    }

    [Fact(DisplayName = "O voto da titular que volta depois do voto do vice conta, e quem desempata continua sendo o vice")]
    public void TitularVoltaEVota_OViceContinuaDesempatando()
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);
        Votar(teste, teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "vice", Favoravel), (teste.Presidencia.Id, "presidencia", Desfavoravel)]);
        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Theory(DisplayName = "A titular que votou antes da substituição desempata, durante a substituição e depois dela")]
    [InlineData(DiaDaSubstituicao)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void TitularVotouAntes_ElaDesempata(int diaDoEncerramento)
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Presidencia, Desfavoravel, DiaAntesDaSubstituicao);
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);

        teste.Encerrar(teste.Vice, diaDoEncerramento).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "A titular que votou antes da substituição e muda o voto na volta continua desempatando")]
    public void TitularVotouAntesEMudaOVoto_ElaDesempata()
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Presidencia, Favoravel, DiaAntesDaSubstituicao);
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);
        Votar(teste, teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Theory(DisplayName = "O voto que o vice deu fora da substituição não desempata depois que a titular volta")]
    [InlineData(DiaAntesDaSubstituicao)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void ViceVotouForaDaSubstituicao_NaoDesempata(int diaDoVoto)
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, Favoravel, diaDoVoto);
        Votar(teste, teste.Integrante, Desfavoravel, DiaDaVoltaDaTitular);

        Codigos(teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto);
    }

    [Fact(DisplayName = "Enquanto o vice substitui a presidência, desempata também o voto que ele deu antes de assumir")]
    public void ViceVotouAntesDeAssumir_DesempataDuranteASubstituicao()
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, Favoravel, DiaAntesDaSubstituicao);
        Votar(teste, teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        teste.Encerrar(teste.Vice, DiaDaSubstituicao).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact(DisplayName = "O voto dado antes de a substituição ser registrada não desempata, ainda que o período dela comece antes do voto")]
    public void SubstituicaoRegistradaDepoisDoVoto_NaoDesempata()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6, registradaNoDia: 5);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        Votar(teste, teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        Codigos(teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto);
    }

    [Fact(DisplayName = "Com a titular de volta, o vice não muda o voto que desempata")]
    public void TitularVolta_OViceNaoMudaOVoto()
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);

        Codigos(teste.Votar(teste.Vice, Desfavoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao);

        teste.VotosQueContam.Should().Equal((teste.Vice.Id, "vice", Favoravel));
    }

    [Fact(DisplayName = "O vice muda o voto durante a substituição, e o último é o que desempata depois da volta da titular")]
    public void ViceMudaOVotoDuranteASubstituicao_OUltimoDesempata()
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        Votar(teste, teste.Vice, Desfavoravel, DiaAntesDaSubstituicao);
        Votar(teste, teste.Integrante, Desfavoravel, DiaDaSubstituicao);
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);

        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Theory(DisplayName = "O vice cujo voto não desempata pode mudá-lo depois da volta da titular")]
    [InlineData(true)]
    [InlineData(false)]
    public void VotoDoViceNaoDesempata_ElePodeMudar(bool titularVotouAntes)
    {
        JulgamentoDeTeste teste = ComSubstituicao();
        if (titularVotouAntes) { Votar(teste, teste.Presidencia, Desfavoravel, DiaAntesDaSubstituicao); }
        Votar(teste, teste.Vice, Favoravel, titularVotouAntes ? DiaDaSubstituicao : DiaAntesDaSubstituicao);

        Votar(teste, teste.Vice, Desfavoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().Contain((teste.Vice.Id, "vice", Desfavoravel));
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a votação espera o voto da titular que voltou")]
    public void TodosOsTitulares_EsperaOVotoDaTitular()
    {
        JulgamentoDeTeste teste = ComSubstituicao(JulgamentoDeTeste.TodosVotam);
        Votar(teste, teste.Vice, Favoravel, DiaDaSubstituicao);
        Votar(teste, teste.Integrante, Desfavoravel, DiaDaVoltaDaTitular);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        Votar(teste, teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        VotacaoDoJulgamento votacao = teste.Julgamento.PropostaAtual!.Votacao!;
        (votacao.SentidoApurado, votacao.Favoraveis, votacao.Desfavoraveis, votacao.Ausentes).Should().Be((Desfavoravel, 1, 2, 0));
    }
}
