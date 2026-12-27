namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;

using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento.JulgamentoDeRecursoErrorCodes;

/// <summary>
/// Onde uma só pessoa decide o recurso não há voto nem votação: quem está com o recurso registra a proposta e a decide direto,
/// no sentido do motivo escolhido.
/// </summary>
public sealed class DecisaoPorUmaSoPessoaTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = ComAPresidencia(new(JulgamentoDeTeste.UmaSoPessoaDecide));

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    private static JulgamentoDeTeste DaClassificacao() =>
        ComAPresidencia(new(JulgamentoDeTeste.UmaSoPessoaDecide, TipoMotivoDeDecisao.Classificacao));

    private static JulgamentoDeTeste ComAPresidencia(JulgamentoDeTeste teste)
    {
        teste.Assumir(teste.Presidencia).IsSuccess.Should().BeTrue();
        return teste;
    }

    [Theory]
    [InlineData(Favoravel)]
    [InlineData(Desfavoravel)]
    public void Decidir_TitularComum_GravaSemVotacaoNoSentidoDoMotivo(SentidoDoMotivo sentido)
    {
        _teste.Atribuir(_teste.Integrante).IsSuccess.Should().BeTrue();
        PropostaDoJulgamento proposta = _teste.Propor(_teste.Integrante);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(sentido);

        DecisaoDeRecurso decisao = _teste.Decidir(_teste.Pedido(motivo), [motivo], dia: 3, quem: _teste.Integrante).Value!;

        (decisao.VotacaoId, decisao.PropostaId, decisao.JulgamentoId).Should().Be((null, proposta.Id, _teste.Julgamento.Id));
        (decisao.Sentido, decisao.MotivoId, decisao.AtoQueAtendeuId).Should().Be((sentido, motivo.MotivoDeDecisaoOrigemId, null));
        (decisao.DecididaPorContaId, decisao.DecididaEm, decisao.Justificativa)
            .Should().Be(("integrante", BancaDeTeste.Dia(3), JulgamentoDeTeste.JustificativaCifrada));
        _teste.Julgamento.Decisao.Should().BeSameAs(decisao);
    }

    [Fact]
    public void Decidir_ComItens_SoAceitaOMotivoDesfavoravel()
    {
        _teste.Propor();
        MotivoDeDecisaoDoProcesso deferimento = _teste.Motivo(Favoravel);
        MotivoDeDecisaoDoProcesso indeferimento = _teste.Motivo(Desfavoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(deferimento) with { ItensDoEdital = ["3.8"] }, [deferimento]))
            .Should().Equal(ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos);
        _teste.Decidir(_teste.Pedido(indeferimento) with { ItensDoEdital = ["3.8"] }, [indeferimento]).Value!
            .ItensDoEdital.Should().Equal("3.8");
    }

    [Fact]
    public void Decidir_FavoravelSemMelhora_RecusaENaoConclui()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        teste.Propor();
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);

        CodigosDe(teste.Decidir(teste.Pedido(motivo), [motivo])).Should().Equal(Codigos.DeferimentoSemMelhora);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_TodasAsRecusasSaemNaOrdemEADecisaoNaoMuda()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        teste.Propor();
        MotivoDeDecisaoDoProcesso indeferimento = teste.Motivo(Desfavoravel);
        DecisaoDeRecurso decisao = teste.Decidir(teste.Pedido(indeferimento), [indeferimento]).Value!;
        MotivoDeDecisaoDoProcesso deferimento = teste.Motivo(Favoravel);

        CodigosDe(teste.Decidir(teste.Pedido(deferimento, justificativa: null), [deferimento], DentroDoPrazo, teste.Integrante))
            .Should().Equal(Codigos.PrazoEmCurso, Codigos.NaoEstaComVoce, Codigos.JulgamentoConcluido,
                Codigos.DeferimentoSemMelhora, Codigos.JustificativaInvalida);
        teste.Julgamento.Decisao.Should().BeSameAs(decisao);
    }

    [Fact]
    public void Decidir_MotivoNaoAceito_NaoConfereOSentidoDele()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        teste.Propor();
        MotivoDeDecisaoDoProcesso deOutroTipo = teste.Motivo(Favoravel, TipoMotivoDeDecisao.HomologacaoDasInscricoes);

        CodigosDe(teste.Decidir(teste.Pedido(deOutroTipo), [deOutroTipo])).Should().Equal(Codigos.MotivoNaoAceito);
    }

    [Fact]
    public void Decidir_SemPropostaOuComOutra_ConfereSoOQueNaoDependeDela()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);
        CodigosDe(teste.Decidir(teste.Pedido(null, justificativa: null), [motivo])).Should().Equal(
            Codigos.VotoSemProposta, Codigos.MotivoNaoInformado, Codigos.JustificativaInvalida);

        teste.Propor();

        CodigosDe(teste.Decidir(teste.Pedido(motivo) with { PropostaId = Guid.CreateVersion7() }, [motivo]))
            .Should().Equal(Codigos.PropostaMudou);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void VotarEEncerrar_RecusamSoPelaFaltaDeVotacao(bool comFaixa, bool comProposta)
    {
        JulgamentoDeTeste teste = ComAPresidencia(
            new(comFaixa ? JulgamentoDeTeste.UmaSoPessoaDecideComFaixa : JulgamentoDeTeste.UmaSoPessoaDecide));
        if (comProposta) { teste.Propor(); }
        teste.Banca.Revogar(teste.Vice, DentroDoPrazo);

        CodigosDe(teste.Votar(teste.Suplente, sentido: null, DentroDoPrazo)).Should().Equal(Codigos.BancaSemVotacao);
        CodigosDe(teste.Encerrar(teste.Presidencia, DentroDoPrazo)).Should().Equal(Codigos.BancaSemVotacao);
        teste.Julgamento.Propostas.SelectMany(static proposta => proposta.Votos).Should().BeEmpty();
    }

    [Fact]
    public void VotarEEncerrar_JulgamentoComOutraBanca_NaoEncontra()
    {
        _teste.Propor();
        _teste.Julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), BancaDeTeste.Dia(2));

        CodigosDe(_teste.Votar(_teste.Presidencia, Favoravel)).Should().Equal(Codigos.JulgamentoNaoEncontrado);
        CodigosDe(_teste.Encerrar(_teste.Presidencia)).Should().Equal(Codigos.JulgamentoNaoEncontrado);
    }

    [Fact]
    public void Consulta_NinguemTemLugarComVotoNemHaVotacao()
    {
        _teste.Propor();

        _teste.Participacao(_teste.Presidencia).Should().Be(new ParticipacaoNaVotacao(Funcao: null, Voto: null, PodeVotar: false));
        _teste.Andamento().Should().BeNull();
    }

    [Fact]
    public void Devolver_PropostaSemVotacao_DeixaOJulgamentoSemPropostaERecebeOutra()
    {
        _teste.Propor();

        _teste.Devolver().IsSuccess.Should().BeTrue();

        _teste.Julgamento.PropostaAtual.Should().BeNull();
        _teste.Propor().Numero.Should().Be(2);
    }
}
