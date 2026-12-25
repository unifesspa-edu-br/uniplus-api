namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>
/// Do dia 3 ao 6 o vice substitui a presidência e vota pelo próprio lugar. O suplente entra no lugar do vice do dia 3 ao 9 e,
/// enquanto a presidência está substituída, vota pelo lugar dela, como integrante.
/// </summary>
public sealed class VotoDoSuplentePeloLugarDaPresidenciaTests
{
    private const int DiaAntesDaSubstituicao = 2;
    private const int DiaDaSubstituicao = 4;
    private const int DiaDaVoltaDaTitular = 7;
    private const int DiaDaVoltaDoVice = 10;

    private static VotacaoDeTeste ComViceNaPresidencia(RegraDeDeliberacao? regra = null)
    {
        VotacaoDeTeste teste = new(regra);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 3, 9);
        return teste;
    }

    [Fact(DisplayName = "Na banca de três, votam o suplente, o vice e o integrante, cada um por um lugar")]
    public void TresVotos_UmPorLugar()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();

        IRegistroDeVoto doSuplente = teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);

        (doSuplente.LugarId, doSuplente.DesignacaoDeQuemVotouId, doSuplente.FuncaoDoVoto)
            .Should().Be((teste.Presidencia.Id, teste.Suplente.Id, FuncaoNaBanca.Integrante));
        teste.VotosQueContam.Should().BeEquivalentTo(
            [(teste.Presidencia.Id, "suplente", Favoravel), (teste.Vice.Id, "vice", Desfavoravel), (teste.Integrante.Id, "integrante", Favoravel)]);
        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Favoravel));
    }

    [Fact(DisplayName = "Com o voto do suplente, cada lugar conta uma vez no placar por função")]
    public void SuplenteVota_NenhumVotoFalta()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);

        teste.VotosPorFuncao(DiaDaSubstituicao).Should().Equal((FuncaoNaBanca.VicePresidencia, 1, 0), (FuncaoNaBanca.Integrante, 2, 0));
    }

    [Fact(DisplayName = "Sem o voto do suplente, o lugar da presidência é o que falta, como de integrante")]
    public void SuplenteNaoVota_FaltaUmVotoDeIntegrante()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);

        teste.VotosPorFuncao(DiaDaSubstituicao).Should().Equal((FuncaoNaBanca.VicePresidencia, 1, 0), (FuncaoNaBanca.Integrante, 1, 1));
    }

    [Fact(DisplayName = "No empate entre o suplente e o vice prevalece o voto do vice")]
    public void Empate_PrevaleceOVotoDoVice()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);

        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "O voto do suplente não desempata: sem o voto do vice, falta o voto da presidência")]
    public void EmpateSemVotoDoVice_FaltaOVotoDaPresidencia()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new FaltaVotoDaPresidencia());
    }

    [Fact(DisplayName = "Se a presidência já tinha votado, o suplente não muda o voto dela, que desempata")]
    public void PresidenciaJaVotou_PrevaleceOVotoDela()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Presidencia, Favoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);

        teste.Conflito(teste.Suplente, Desfavoravel, DiaDaSubstituicao).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Favoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "A titular que volta depois do voto do suplente não vota, e o suplente não vota de novo pelo lugar do vice")]
    public void TitularVoltaDepoisDoVoto_OVotoDoSuplenteVale()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);

        teste.Conflito(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        teste.LugarDe(teste.Suplente, DiaDaVoltaDaTitular).Should().BeNull();
        teste.VotosQueContam.Should().Equal((teste.Presidencia.Id, "suplente", Favoravel));
    }

    [Fact(DisplayName = "Depois que a titular volta, o voto do suplente pelo lugar dela forma maioria com o do vice")]
    public void TitularVoltaDepoisDoVoto_AMaioriaDecideComOVotoDoVice()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaVoltaDaTitular);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new FaltaVotoDaPresidencia());

        teste.Votar(teste.Vice, Desfavoravel, DiaDaVoltaDoVice);

        teste.Contar(teste.Presidencia, DiaDaVoltaDoVice).Should().Be(new SentidoApurado(Favoravel));
    }

    [Fact(DisplayName = "A titular que volta antes do voto do suplente vota pelo próprio lugar, e o suplente, pelo do vice")]
    public void TitularVoltaAntesDoVoto_CadaUmVotaPeloSeuLugar()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia();

        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);
        teste.Votar(teste.Suplente, Favoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "presidencia", Desfavoravel), (teste.Vice.Id, "suplente", Favoravel)]);
        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a contagem espera os três votos")]
    public void TodosOsTitulares_EsperaOsTresVotos()
    {
        VotacaoDeTeste teste = ComViceNaPresidencia(VotacaoDeTeste.TodosVotam);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);
        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new FaltamVotos(1));

        teste.Votar(teste.Suplente, Desfavoravel, DiaDaSubstituicao);

        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Favoravel));
    }

    [Fact(DisplayName = "O suplente que votou pelo lugar do vice antes de ele assumir continua nesse lugar, e o vice vota pelo da presidência")]
    public void SuplenteJaVotouPeloVice_CadaUmTemUmVoto()
    {
        VotacaoDeTeste teste = new();
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 9);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Suplente, Favoravel, DiaAntesDaSubstituicao);

        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);

        teste.Conflito(teste.Suplente, Favoravel, DiaDaSubstituicao).Should().Be(ConflitoNoLugar.MesmoSentidoDoAnterior);
        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "suplente", Favoravel), (teste.Presidencia.Id, "vice", Desfavoravel)]);
        teste.Contar(teste.Vice, DiaDaSubstituicao).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }
}
