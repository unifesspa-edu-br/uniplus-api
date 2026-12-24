namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>
/// O suplente substitui o vice até o dia 3 e vota no dia 2. Do dia 3 ao 6 o vice substitui a presidência e, como o lugar dele já
/// tem o voto do suplente, vota pelo lugar da presidência, com o voto que desempata.
/// </summary>
public sealed class VotoDoVicePeloLugarDaPresidenciaTests
{
    private const int DiaDoSuplente = 2;
    private const int DiaDoVice = 4;
    private const int DiaDaVoltaDaTitular = 7;

    private static VotacaoDeTeste ComVotoDoSuplente(RegraDeDeliberacao? regra = null)
    {
        VotacaoDeTeste teste = new(regra);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 3);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Suplente, Favoravel, DiaDoSuplente);
        return teste;
    }

    [Fact(DisplayName = "O vice vota pelo lugar da presidência, e o voto do suplente continua no lugar do vice")]
    public void Vice_VotaPeloLugarDaPresidencia()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();

        teste.LugarDe(teste.Vice, DiaDoVice).Should().Be(
            new LugarDeVoto(teste.Presidencia.Id, teste.Vice.Id, FuncaoNaBanca.Presidencia));
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "suplente", Favoravel), (teste.Presidencia.Id, "vice", Desfavoravel)]);
    }

    [Theory(DisplayName = "No empate prevalece o voto do vice, durante a substituição e depois que a titular volta")]
    [InlineData(DiaDoVice)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void Empate_PrevaleceOVotoDoVice(int diaDaContagem)
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Contar(teste.Vice, diaDaContagem).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "A titular que volta não vota de novo, e o vice não muda mais o voto")]
    public void TitularVolta_NinguemMudaOVoto()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Conflito(teste.Presidencia, Favoravel, DiaDaVoltaDaTitular).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);
        teste.LugarDe(teste.Vice, DiaDaVoltaDaTitular).Should().BeNull();
        teste.VotosQueContam.Should().Contain((teste.Presidencia.Id, "vice", Desfavoravel));
    }

    [Fact(DisplayName = "Com o lugar do vice vago e a titular de volta, o vice não vota de novo, e o voto dele pela presidência fica")]
    public void TitularVoltaComOLugarDoViceVago_OVotoDaPresidenciaFica()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 3, 9);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Suplente, Favoravel, DiaDoVice);

        teste.LugarDe(teste.Vice, DiaDaVoltaDaTitular).Should().BeNull();
        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "vice", Desfavoravel), (teste.Integrante.Id, "suplente", Favoravel)]);
    }

    [Fact(DisplayName = "A titular que volta antes de o vice votar vota pelo próprio lugar e desempata")]
    public void TitularVoltaSemVotoDoVice_Desempata()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();

        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);

        teste.Contar(teste.Presidencia, DiaDaVoltaDaTitular).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "O vice muda o próprio voto no lugar da presidência, e repetir o mesmo voto é conflito")]
    public void Vice_MudaOProprioVoto()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Conflito(teste.Vice, Desfavoravel, DiaDoVice).Should().Be(ConflitoNoLugar.MesmoSentidoDoAnterior);
        IRegistroDeVoto novo = teste.Votar(teste.Vice, Favoravel, DiaDoVice);

        (novo.LugarId, novo.NumeroNoLugar).Should().Be((teste.Presidencia.Id, 2));
        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new SentidoApurado(Favoravel));
    }

    [Fact(DisplayName = "O voto do suplente não desempata: sem o voto do vice, falta o voto da presidência")]
    public void EmpateSemVotoDoVice_FaltaOVotoDaPresidencia()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);

        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new FaltaVotoDaPresidencia());
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a contagem espera o voto do vice")]
    public void TodosOsTitulares_EsperaOVotoDoVice()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente(VotacaoDeTeste.TodosVotam);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);
        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new FaltamVotos(1));

        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new SentidoApurado(Desfavoravel));
    }

    [Fact(DisplayName = "Se a presidência já tinha votado, o voto dela continua valendo e desempata, e o vice não vota")]
    public void PresidenciaJaVotou_PrevaleceOVotoDela()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Presidencia, Desfavoravel, DiaDoSuplente);

        teste.Conflito(teste.Vice, Favoravel, DiaDoVice).Should().Be(ConflitoNoLugar.OutraPessoaJaVotou);

        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "O vice que já votou pelo próprio lugar continua nele depois de assumir a presidência")]
    public void ViceJaVotouPeloProprioLugar_ContinuaNele()
    {
        VotacaoDeTeste teste = new();
        teste.Votar(teste.Vice, Favoravel, DiaDoSuplente);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);

        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Integrante, Favoravel, DiaDoVice);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "vice", Desfavoravel), (teste.Integrante.Id, "integrante", Favoravel)]);
        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new SentidoApurado(Desfavoravel) { PorDesempate = true });
    }

    [Fact(DisplayName = "O suplente que passa a votar por outro lugar não tira o voto do vice do lugar da presidência")]
    public void SuplenteMudaDeLugar_OVotoDoViceFica()
    {
        VotacaoDeTeste teste = ComVotoDoSuplente(VotacaoDeTeste.TodosVotam);
        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 3, 6);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Votar(teste.Suplente, Favoravel, DiaDoVice);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "vice", Desfavoravel), (teste.Integrante.Id, "suplente", Favoravel)]);
        teste.Contar(teste.Vice, DiaDoVice).Should().Be(new FaltamVotos(1));
    }
}
