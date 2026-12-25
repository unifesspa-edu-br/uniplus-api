namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>
/// Na banca de três titulares que só decide com os três votos, quem está em substituição não é esperado: o voto do substituto em
/// exercício completa a votação. Sem substituto, ela fica aberta.
/// </summary>
public sealed class EncerramentoComSubstitutoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    [Fact]
    public void TitularSubstituido_OVotoDoSuplenteEncerraSemEsperarODoTitular()
    {
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 1, 5);
        _teste.Votar(_teste.Presidencia).Value!.Encerrada.Should().BeNull();
        _teste.Votar(_teste.Vice).Value!.Encerrada.Should().BeNull();

        VotacaoDaAvaliacao encerrada = _teste.Votar(_teste.Suplente).Value!.Encerrada!;

        encerrada.Resultado!.Apuracao.Favoraveis.Should().Be(3);
        CodigosDe(_teste.Votar(_teste.Integrante).Errors).Should().Contain(Codigos.NumeroEncerrado);
    }

    [Fact]
    public void DoisPresentesSemSubstituto_AVotacaoFicaAbertaEDizQuantosVotosFaltam()
    {
        _teste.Votar(_teste.Presidencia).Value!.Encerrada.Should().BeNull();
        _teste.Votar(_teste.Vice).Value!.Encerrada.Should().BeNull();

        CodigosDe(_teste.Votar(_teste.Suplente).Errors).Should().Equal(Codigos.SemLugar);
        _teste.Encerrar(_teste.Presidencia).Errors.Should().ContainSingle()
            .Which.Error.Should().BeEquivalentTo(new { Code = Codigos.FaltamVotos, Message = "Falta 1 voto para encerrar a votação." });
    }

    [Fact]
    public void PresidenciaSubstituidaPeloViceEViceSubstituidoPeloSuplente_OVotoDoSuplenteEncerra()
    {
        _teste.Banca.Substituir(_teste.Presidencia, _teste.Vice, 1, 5);
        _teste.Banca.Substituir(_teste.Vice, _teste.Suplente, 1, 5);
        _teste.Votar(_teste.Vice).Value!.Encerrada.Should().BeNull();
        _teste.Votar(_teste.Integrante).Value!.Encerrada.Should().BeNull();
        CodigosDe(_teste.Votar(_teste.Presidencia).Errors).Should().Equal(Codigos.SemLugar);

        VotacaoDaAvaliacao encerrada = _teste.Votar(_teste.Suplente).Value!.Encerrada!;

        encerrada.Resultado!.Apuracao.Favoraveis.Should().Be(3);
    }
}
