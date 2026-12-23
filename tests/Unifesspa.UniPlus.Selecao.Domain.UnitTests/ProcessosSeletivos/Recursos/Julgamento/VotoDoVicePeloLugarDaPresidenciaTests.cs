namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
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

    private static JulgamentoDeTeste ComVotoDoSuplente(RegraDeDeliberacao? regra = null)
    {
        JulgamentoDeTeste teste = new(regra);
        teste.Propor();
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 3);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Suplente, Favoravel, DiaDoSuplente).IsSuccess.Should().BeTrue();
        return teste;
    }

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact(DisplayName = "O vice vota pelo lugar da presidência, e o voto do suplente continua no lugar do vice")]
    public void Vice_VotaPeloLugarDaPresidencia()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();

        VotoDoJulgamento voto = teste.Votar(teste.Vice, Desfavoravel, DiaDoVice).Value!;

        (voto.LugarId, voto.DesignacaoDeQuemVotouId, voto.FuncaoDoVoto).Should().Be((teste.Presidencia.Id, teste.Vice.Id, FuncaoNaBanca.Presidencia));
        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "suplente", Favoravel), (teste.Presidencia.Id, "vice", Desfavoravel)]);
    }

    [Theory(DisplayName = "No empate prevalece o voto do vice, durante a substituição e depois que a titular volta")]
    [InlineData(DiaDoVice)]
    [InlineData(DiaDaVoltaDaTitular)]
    public void Empate_PrevaleceOVotoDoVice(int diaDoEncerramento)
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Vice, diaDoEncerramento).Value!;

        (votacao.SentidoApurado, votacao.Favoraveis, votacao.Desfavoraveis, votacao.Ausentes).Should().Be((Desfavoravel, 1, 1, 1));
    }

    [Fact(DisplayName = "A titular que volta não vota de novo, e o vice não muda mais o voto")]
    public void TitularVolta_NinguemMudaOVoto()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        Codigos(teste.Votar(teste.Presidencia, Favoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        Codigos(teste.Votar(teste.Vice, Favoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao);
        teste.VotosQueContam.Should().Contain((teste.Presidencia.Id, "vice", Desfavoravel));
    }

    [Fact(DisplayName = "Com o lugar do vice vago e a titular de volta, o vice não vota de novo, e o voto dele pela presidência fica")]
    public void TitularVoltaComOLugarDoViceVago_OVotoDaPresidenciaFica()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 3, 9);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Suplente, Favoravel, DiaDoVice);

        Codigos(teste.Votar(teste.Vice, Favoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "vice", Desfavoravel), (teste.Integrante.Id, "suplente", Favoravel)]);
    }

    [Fact(DisplayName = "A titular que volta antes de o vice votar vota pelo próprio lugar e desempata")]
    public void TitularVoltaSemVotoDoVice_Desempata()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();

        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular).IsSuccess.Should().BeTrue();

        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "O vice muda o próprio voto no lugar da presidência, e repetir o mesmo voto é recusado")]
    public void Vice_MudaOProprioVoto()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        Codigos(teste.Votar(teste.Vice, Desfavoravel, DiaDoVice)).Should().Equal(JulgamentoDeRecursoErrorCodes.VotoRepetido);
        VotoDoJulgamento novo = teste.Votar(teste.Vice, Favoravel, DiaDoVice).Value!;

        (novo.LugarId, novo.NumeroNoLugar).Should().Be((teste.Presidencia.Id, 2));
        teste.Encerrar(teste.Vice, DiaDoVice).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact(DisplayName = "O voto do suplente não desempata: sem o voto do vice, o encerramento é recusado")]
    public void EmpateSemVotoDoVice_RecusaOEncerramento()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);

        Codigos(teste.Encerrar(teste.Vice, DiaDoVice)).Should().Equal(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto);
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a votação espera o voto do vice")]
    public void TodosOsTitulares_EsperaOVotoDoVice()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente(JulgamentoDeTeste.TodosVotam);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDoVice);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        (teste.Julgamento.PropostaAtual!.Votacao?.Desfavoraveis, teste.Julgamento.PropostaAtual!.Votacao?.Ausentes).Should().Be((2, 0));
    }

    [Fact(DisplayName = "Se a presidência já tinha votado, o voto dela continua valendo e desempata, e o vice não vota")]
    public void PresidenciaJaVotou_PrevaleceOVotoDela()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente();
        teste.Votar(teste.Presidencia, Desfavoravel, DiaDoSuplente);

        Codigos(teste.Votar(teste.Vice, Favoravel, DiaDoVice)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);

        teste.Encerrar(teste.Vice, DiaDoVice).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "O vice que já votou pelo próprio lugar continua nele depois de assumir a presidência")]
    public void ViceJaVotouPeloProprioLugar_ContinuaNele()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Votar(teste.Vice, Favoravel, DiaDoSuplente);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);

        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);
        teste.Votar(teste.Integrante, Favoravel, DiaDoVice);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "vice", Desfavoravel), (teste.Integrante.Id, "integrante", Favoravel)]);
        teste.Encerrar(teste.Vice, DiaDoVice).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "O suplente que passa a votar por outro lugar não tira o voto do vice do lugar da presidência")]
    public void SuplenteMudaDeLugar_OVotoDoViceFica()
    {
        JulgamentoDeTeste teste = ComVotoDoSuplente(JulgamentoDeTeste.TodosVotam);
        teste.Banca.Substituir(teste.Integrante, teste.Suplente, 3, 6);
        teste.Votar(teste.Vice, Desfavoravel, DiaDoVice);

        teste.Votar(teste.Suplente, Favoravel, DiaDoVice).IsSuccess.Should().BeTrue();

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "vice", Desfavoravel), (teste.Integrante.Id, "suplente", Favoravel)]);
        teste.Julgamento.PropostaAtual!.Votacao?.SentidoApurado.Should().Be(Desfavoravel);
    }
}
