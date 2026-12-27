namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static AvaliacaoEmVotacaoDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

/// <summary>As recusas do encerramento saem juntas e na ordem; só a contagem depende de outra, a da votação informada.</summary>
public sealed class RecusasDoEncerramentoTests
{
    private static readonly FieldError Publicado = new(null, AvaliacaoDaConvocacaoErrors.ResultadoPublicado());

    private readonly AvaliacaoEmVotacaoDeTeste _teste = new(QuorumDois);

    [Fact]
    public void Encerrar_NumeroQueNaoEstaValendo_NaoContaOsVotosEJuntaAsDemais()
    {
        _teste.Banca.Revogar(_teste.Vice, 1);

        CodigosDe(_teste.Encerrar(_teste.Presidencia, numero: 2, daSituacao: Publicado).Errors)
            .Should().Equal(Publicado.Error.Code, Codigos.NumeroEncerrado, Codigos.DesignacaoIncompleta);
    }

    [Fact]
    public void Votar_UltimoVotoComTitularPorDesignar_NaoEncerraSozinho()
    {
        AvaliacaoEmVotacaoDeTeste teste = new();
        teste.Votar(teste.Vice);
        teste.Banca.Revogar(teste.Vice, 1);
        teste.Votar(teste.Presidencia);

        teste.Votar(teste.Integrante).Value!.Encerrada.Should().BeNull();

        CodigosDe(teste.Encerrar(teste.Presidencia).Errors).Should().Equal(Codigos.DesignacaoIncompleta);
    }

    [Fact]
    public void Encerrar_BancaIncompletaSemVotos_DizTambemQuantosVotosFaltam()
    {
        _teste.Banca.Revogar(_teste.Vice, 1);

        IReadOnlyList<FieldError> recusas = _teste.Encerrar(_teste.Presidencia, daSituacao: Publicado).Errors;

        CodigosDe(recusas).Should().Equal(Publicado.Error.Code, Codigos.DesignacaoIncompleta, Codigos.FaltamVotos);
        recusas[2].Error.Message.Should().Be("Faltam 2 votos para encerrar a votação.");
    }

    [Fact]
    public void Encerrar_ComUmVotoAMenos_DizQueFaltaUm()
    {
        _teste.Votar(_teste.Integrante);

        _teste.Encerrar(_teste.Presidencia).Errors.Should().ContainSingle()
            .Which.Error.Message.Should().Be("Falta 1 voto para encerrar a votação.");
    }

    [Theory]
    [InlineData("FAVORAVEL")]
    [InlineData("DESFAVORAVEL")]
    public void Encerrar_DoisVotosSemAPresidencia_ERecusadoSejamIguaisOuDivididos(string doIntegrante)
    {
        _teste.Votar(_teste.Vice);
        _teste.Votar(_teste.Integrante, Informado(doIntegrante));

        FieldError recusa = _teste.Encerrar(_teste.Presidencia).Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code, recusa.Error.Message).Should().Be((
            null, Codigos.VotosInsuficientesParaEncerrar,
            "Com esta quantidade de votos, a votação ainda não pode ser encerrada. Aguarde os votos que faltam."));
    }

    [Theory]
    [InlineData(1, "Falta 1 titular designado para a banca decidir.")]
    [InlineData(2, "Faltam 2 titulares designados para a banca decidir.")]
    public void Encerrar_ComTitularPorDesignar_DizQuantosFaltam(int faltam, string mensagem)
    {
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Integrante);
        _teste.Banca.Revogar(_teste.Vice, 1);
        if (faltam == 2)
        {
            _teste.Banca.Revogar(_teste.Integrante, 1);
        }

        FieldError recusa = _teste.Encerrar(_teste.Presidencia).Errors.Should().ContainSingle().Subject;

        (recusa.Error.Code, recusa.Error.Message).Should().Be((Codigos.DesignacaoIncompleta, mensagem));
    }

    [Fact]
    public void Encerrar_VotacaoJaEncerrada_ERecusadoSemContarDeNovo()
    {
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Vice);
        _teste.Encerrar(_teste.Presidencia).IsSuccess.Should().BeTrue();

        CodigosDe(_teste.Encerrar(_teste.Presidencia, daSituacao: Publicado).Errors)
            .Should().Equal(Publicado.Error.Code, Codigos.NumeroEncerrado);
    }

    [Fact]
    public void Encerrar_SoComRecusaDaSituacao_NaoEncerra()
    {
        _teste.Votar(_teste.Presidencia);
        _teste.Votar(_teste.Vice);

        CodigosDe(_teste.Encerrar(_teste.Presidencia, daSituacao: Publicado).Errors).Should().Equal(Publicado.Error.Code);
        _teste.Votacoes.RecusasParaEncerrar(_teste.Atuacao(_teste.Presidencia), new(1, [])).Should().BeEmpty();
    }

    [Fact]
    public void Encerrar_RegraQueAContagemNaoAtende_Lanca()
    {
        RegraDeDeliberacao semVotacao = ProcessosSeletivos.Bancas.Votacao.RegrasEVotosDeTeste.Criar(
            Domain.Enums.ModoDeDeliberacao.AtoIndividual, 1, new(null, null, null, null, null));

        FluentActions.Invoking(() => _teste.Votacoes.Encerrar(
                _teste.Atuacao(_teste.Presidencia) with { Regra = semVotacao }, new(1, [])))
            .Should().Throw<ArgumentException>().WithParameterName("atuacao");
    }
}
