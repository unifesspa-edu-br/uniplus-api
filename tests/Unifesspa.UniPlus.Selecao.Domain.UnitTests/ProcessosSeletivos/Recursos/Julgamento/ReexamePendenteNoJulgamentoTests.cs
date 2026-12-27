namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>Com documento reenviado por reexaminar, nenhum ato do julgamento é aceito (UNI-REQ-0633).</summary>
public sealed class ReexamePendenteNoJulgamentoTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    private string[] ComDocumentoPendente<T>(Func<Result<T>> ato)
    {
        _teste.DocumentosPorConcluir = 1;
        string[] recusas = [.. CodigosDe(ato())];
        _teste.DocumentosPorConcluir = 0;
        return recusas;
    }

    [Fact]
    public void ProporEVotar_ComDocumentoPendente_SaoRecusados()
    {
        _teste.Propor();

        ComDocumentoPendente(() => _teste.RegistrarProposta(dia: 2)).Should().Equal(Codigos.ReexamePendente);
        ComDocumentoPendente(() => _teste.Votar(_teste.Integrante, Favoravel)).Should().Equal(Codigos.ReexamePendente);

        _teste.Julgamento.Propostas.Should().ContainSingle().Which.Votos.Should().BeEmpty();
    }

    [Fact]
    public void Encerrar_ComDocumentoPendente_Recusado_EAceitoDepoisDoReexame()
    {
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Integrante, Favoravel);

        ComDocumentoPendente(() => _teste.Encerrar(_teste.Presidencia)).Should().Equal(Codigos.ReexamePendente);

        _teste.Encerrar(_teste.Presidencia).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Devolver_ComDocumentoPendente_Recusado_EAceitoDepoisDoReexame()
    {
        _teste.Propor();

        ComDocumentoPendente(() => _teste.Devolver()).Should().Equal(Codigos.ReexamePendente);

        _teste.Devolver().IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Decidir_ComDocumentoPendente_Recusado_EAceitoDepoisDoReexame()
    {
        _teste.Propor();
        _teste.EncerrarVotacao(Favoravel);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);

        ComDocumentoPendente(() => _teste.Decidir(_teste.Pedido(motivo), [motivo])).Should().Equal(Codigos.ReexamePendente);

        _teste.Decidir(_teste.Pedido(motivo), [motivo]).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Decidir_ComDocumentoPendente_AcumulaAsDemaisRecusasNaOrdem()
    {
        _teste.DocumentosPorConcluir = 1;

        CodigosDe(_teste.Decidir(_teste.Pedido(motivo: null, justificativa: null), [])).Should().Equal(
            Codigos.ReexamePendente, Codigos.VotoSemProposta, Codigos.MotivoNaoInformado, Codigos.JustificativaInvalida);
    }

    [Fact]
    public void Propor_ComOPrazoAbertoEDocumentoPendente_RecusaSoPeloPrazo()
    {
        _teste.DocumentosPorConcluir = 1;

        CodigosDe(_teste.RegistrarProposta(dia: DentroDoPrazo)).Should().Equal(Codigos.PrazoEmCurso);
    }

    [Fact]
    public void AssumirEAtribuir_ComDocumentoPendente_Continuam()
    {
        JulgamentoDeTeste teste = new(JulgamentoDeTeste.UmaSoPessoaDecide) { DocumentosPorConcluir = 1 };

        teste.Assumir(teste.Integrante).IsSuccess.Should().BeTrue();
        teste.Atribuir(teste.Vice).IsSuccess.Should().BeTrue();

        CodigosDe(teste.RegistrarProposta(dia: 2, quem: teste.Vice)).Should().Equal(Codigos.ReexamePendente);
    }
}
