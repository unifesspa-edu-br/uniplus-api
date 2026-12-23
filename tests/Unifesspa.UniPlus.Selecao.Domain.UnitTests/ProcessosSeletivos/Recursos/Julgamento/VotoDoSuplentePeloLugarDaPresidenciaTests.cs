namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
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

    private static JulgamentoDeTeste ComViceNaPresidencia(RegraDeDeliberacao? regra = null)
    {
        JulgamentoDeTeste teste = new(regra);
        teste.Propor();
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 3, 9);
        return teste;
    }

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    [Fact(DisplayName = "Na banca de três com quórum dois, votam o suplente, o vice e o integrante, cada um por um lugar")]
    public void TresVotos_UmPorLugar()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();

        VotoDoJulgamento doSuplente = teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao).Value!;
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);

        (doSuplente.LugarId, doSuplente.DesignacaoDeQuemVotouId, doSuplente.FuncaoDoVoto)
            .Should().Be((teste.Presidencia.Id, teste.Suplente.Id, FuncaoNaBanca.Integrante));
        VotacaoDoJulgamento votacao = teste.Encerrar(teste.Vice, DiaDaSubstituicao).Value!;
        (votacao.SentidoApurado, votacao.Favoraveis, votacao.Desfavoraveis, votacao.Ausentes).Should().Be((Favoravel, 2, 1, 0));
    }

    [Fact(DisplayName = "No empate entre o suplente e o vice prevalece o voto do vice")]
    public void Empate_PrevaleceOVotoDoVice()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);

        teste.Encerrar(teste.Vice, DiaDaSubstituicao).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "O voto do suplente não desempata: sem o voto do vice, o encerramento é recusado")]
    public void EmpateSemVotoDoVice_RecusaOEncerramento()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Desfavoravel, DiaDaSubstituicao);

        Codigos(teste.Encerrar(teste.Vice, DiaDaSubstituicao)).Should().Equal(JulgamentoDeRecursoErrorCodes.PresidenteSemVoto);
    }

    [Fact(DisplayName = "Se a presidência já tinha votado, o suplente não muda o voto dela, que desempata")]
    public void PresidenciaJaVotou_PrevaleceOVotoDela()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Presidencia, Favoravel, DiaAntesDaSubstituicao);
        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);

        Codigos(teste.Votar(teste.Suplente, Desfavoravel, DiaDaSubstituicao)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);

        teste.Encerrar(teste.Vice, DiaDaSubstituicao).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact(DisplayName = "A titular que volta depois do voto do suplente não vota, e o suplente não vota de novo pelo lugar do vice")]
    public void TitularVoltaDepoisDoVoto_OVotoDoSuplenteVale()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);

        Codigos(teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.LugarJaVotou);
        Codigos(teste.Votar(teste.Suplente, Desfavoravel, DiaDaVoltaDaTitular)).Should().Equal(JulgamentoDeRecursoErrorCodes.SemLugarNaVotacao);

        teste.VotosQueContam.Should().Equal((teste.Presidencia.Id, "suplente", Favoravel));
    }

    [Fact(DisplayName = "A maioria formada com o voto do suplente vale depois que a titular volta")]
    public void TitularVoltaDepoisDoVoto_AMaioriaEncerra()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();
        teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaVoltaDaTitular);

        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Favoravel);
    }

    [Fact(DisplayName = "A titular que volta antes do voto do suplente vota pelo próprio lugar, e o suplente, pelo do vice")]
    public void TitularVoltaAntesDoVoto_CadaUmVotaPeloSeuLugar()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia();

        teste.Votar(teste.Presidencia, Desfavoravel, DiaDaVoltaDaTitular);
        teste.Votar(teste.Suplente, Favoravel, DiaDaVoltaDaTitular);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Presidencia.Id, "presidencia", Desfavoravel), (teste.Vice.Id, "suplente", Favoravel)]);
        teste.Encerrar(teste.Presidencia, DiaDaVoltaDaTitular).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }

    [Fact(DisplayName = "No encerramento por todos os titulares, a votação espera os três votos")]
    public void TodosOsTitulares_EsperaOsTresVotos()
    {
        JulgamentoDeTeste teste = ComViceNaPresidencia(JulgamentoDeTeste.TodosVotam);
        teste.Votar(teste.Vice, Favoravel, DiaDaSubstituicao);
        teste.Votar(teste.Integrante, Favoravel, DiaDaSubstituicao);
        teste.Julgamento.PropostaAtual!.Votacao.Should().BeNull();

        teste.Votar(teste.Suplente, Desfavoravel, DiaDaSubstituicao);

        (teste.Julgamento.PropostaAtual!.Votacao?.Favoraveis, teste.Julgamento.PropostaAtual!.Votacao?.Desfavoraveis).Should().Be((2, 1));
    }

    [Fact(DisplayName = "O suplente que votou pelo lugar do vice antes de ele assumir continua nesse lugar, e o vice vota pelo da presidência")]
    public void SuplenteJaVotouPeloVice_CadaUmTemUmVoto()
    {
        JulgamentoDeTeste teste = new();
        teste.Propor();
        teste.Banca.Substituir(teste.Vice, teste.Suplente, 1, 9);
        teste.Banca.Substituir(teste.Presidencia, teste.Vice, 3, 6);
        teste.Votar(teste.Suplente, Favoravel, DiaAntesDaSubstituicao);

        teste.Votar(teste.Vice, Desfavoravel, DiaDaSubstituicao);
        Codigos(teste.Votar(teste.Suplente, Favoravel, DiaDaSubstituicao)).Should().Equal(JulgamentoDeRecursoErrorCodes.VotoRepetido);

        teste.VotosQueContam.Should().BeEquivalentTo([(teste.Vice.Id, "suplente", Favoravel), (teste.Presidencia.Id, "vice", Desfavoravel)]);
        teste.Encerrar(teste.Vice, DiaDaSubstituicao).Value!.SentidoApurado.Should().Be(Desfavoravel);
    }
}
