namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>As recusas de votar e de encerrar saem juntas e na ordem (UNI-REQ-0429).</summary>
public sealed class RecusasDoJulgamentoTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    private void EncerrarVotacao()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);
    }

    [Theory]
    [InlineData(null)]
    [InlineData((SentidoDoMotivo)9)]
    public void Votar_TodasAsRecusasDeQuemNaoTemLugar_SaemNaOrdem(SentidoDoMotivo? sentido)
    {
        _teste.Concluir();
        _teste.Banca.Revogar(_teste.Vice, DentroDoPrazo);

        CodigosDe(_teste.Votar(_teste.Suplente, sentido, DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.SentidoInvalido, Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta,
            Codigos.SemLugarNaVotacao, Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada);
    }

    [Fact]
    public void Votar_TodasAsRecusasDeQuemTemLugarVotadoPorOutra_SaemNaOrdem()
    {
        _teste.Concluir();
        _teste.Banca.Substituir(_teste.Integrante, _teste.Suplente, 0, 5);
        _teste.Banca.Revogar(_teste.Vice, DentroDoPrazo);

        CodigosDe(_teste.Votar(_teste.Suplente, null, DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.SentidoInvalido, Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta,
            Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada, Codigos.LugarJaVotou);
    }

    [Fact]
    public void Votar_VotoRepetidoDepoisDoEncerramento_AcumulaAsDuasRecusas()
    {
        EncerrarVotacao();

        CodigosDe(_teste.Votar(_teste.Integrante, Favoravel)).Should().Equal(Codigos.VotacaoEncerrada, Codigos.VotoRepetido);
    }

    [Fact]
    public void Votar_SemProposta_RecusaSemConferirOLugarNaVotacao() =>
        CodigosDe(_teste.Votar(_teste.Integrante, null, DentroDoPrazo)).Should().Equal(
            Codigos.SentidoInvalido, Codigos.PrazoEmCurso, Codigos.VotoSemProposta);

    [Fact]
    public void Votar_OutraProposta_RecusaSemConferirEncerramentoNemLugar()
    {
        EncerrarVotacao();

        CodigosDe(_teste.Votar(_teste.Integrante, Favoravel, propostaId: Guid.CreateVersion7())).Should().Equal(Codigos.PropostaMudou);
    }

    [Fact]
    public void Votar_Recusado_NaoRegistraVoto()
    {
        PropostaDoJulgamento proposta = _teste.Propor();

        _teste.Votar(_teste.Integrante, Favoravel, impedida: true).IsFailure.Should().BeTrue();

        proposta.Votos.Should().BeEmpty();
    }

    [Theory]
    [InlineData(JulgamentoDeTeste.FimDoPrazo, true)]
    [InlineData(DentroDoPrazo, false)]
    public void Votar_SoAPartirDoFimDoPrazo(int dia, bool aceita)
    {
        _teste.Propor();

        CodigosDe(_teste.Votar(_teste.Integrante, Favoravel, dia)).Should().Equal(aceita ? [] : [Codigos.PrazoEmCurso]);
    }

    [Fact]
    public void Encerrar_TodasAsRecusasSemQuorum_SaemNaOrdem()
    {
        _teste.Propor();
        _teste.Banca.Revogar(_teste.Presidencia, DentroDoPrazo);

        Result<VotacaoDoJulgamento> resultado = _teste.Encerrar(_teste.Vice, DentroDoPrazo, impedida: true);

        CodigosDe(resultado).Should().Equal(Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta, Codigos.QuorumNaoAtingido);
        resultado.Errors[2].Error.Message.Should().Be("Falta 1 titular designado para a banca julgar.");
    }

    [Fact]
    public void Encerrar_TodasAsRecusasComEmpate_SaemNaOrdem()
    {
        _teste.Propor();
        _teste.Votar(_teste.Vice, Favoravel);
        _teste.Votar(_teste.Integrante, Desfavoravel);
        _teste.Banca.Revogar(_teste.Presidencia, DentroDoPrazo);

        CodigosDe(_teste.Encerrar(_teste.Vice, DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta, Codigos.PresidenteSemVoto);
    }

    [Fact]
    public void Encerrar_JaEncerrada_RecusaSemContarDeNovo()
    {
        EncerrarVotacao();
        _teste.Banca.Revogar(_teste.Vice, DentroDoPrazo);

        CodigosDe(_teste.Encerrar(_teste.Presidencia, DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta, Codigos.VotacaoEncerrada);
    }

    [Fact]
    public void Encerrar_JulgamentoConcluido_TodasAsRecusasSaemNaOrdem()
    {
        _teste.Concluir();
        _teste.Banca.Revogar(_teste.Vice, DentroDoPrazo);

        CodigosDe(_teste.Encerrar(_teste.Presidencia, DentroDoPrazo, impedida: true)).Should().Equal(
            Codigos.ImpedidoDeJulgar, Codigos.PrazoEmCurso, Codigos.DesignacaoIncompleta, Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada);
    }

    [Fact]
    public void Encerrar_SemPropostaOuComOutra_RecusaSemConferirOQuorum()
    {
        CodigosDe(_teste.Encerrar(_teste.Presidencia)).Should().Equal(Codigos.VotoSemProposta);
        _teste.Propor();
        CodigosDe(_teste.Encerrar(_teste.Presidencia, propostaId: Guid.CreateVersion7())).Should().Equal(Codigos.PropostaMudou);
    }
}
