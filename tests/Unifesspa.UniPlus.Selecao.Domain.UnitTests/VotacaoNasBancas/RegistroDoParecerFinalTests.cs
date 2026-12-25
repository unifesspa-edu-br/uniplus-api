namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;
using static ParecerFinalDeTeste;

using Codigos = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao.VotacaoDaBancaErrorCodes;

public sealed class RegistroDoParecerFinalTests
{
    private readonly AvaliacaoDaConvocacao _avaliacao = CadastroConcluidoDeTeste.AvaliacaoLivre();
    private readonly AvaliacaoEmVotacaoDeTeste _teste;

    private static readonly FieldError Publicado = new(null, AvaliacaoDaConvocacaoErrors.ResultadoPublicado());

    public RegistroDoParecerFinalTests() => _teste = new(avaliacaoId: _avaliacao.Id);

    [Fact]
    public void ConferirParecerFinal_VotacaoEncerradaComSentido_DevolveAVotacaoQueDecidiu()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;

        Result<VotacaoDaAvaliacao> conferido = votacoes.ConferirParecerFinal(Pedido(votacoes));

        conferido.Value.Should().BeSameAs(votacoes.Encerradas.Single());
        votacoes.SentidoDaDecisao.Should().Be(SentidoDoMotivo.Favoravel);
    }

    [Fact]
    public void ConferirParecerFinal_VotacaoAberta_RecusaSemCompararONumero()
    {
        _teste.Votar(_teste.Presidencia);
        VotacoesDaAvaliacao votacoes = _teste.Votacoes;

        Result<VotacaoDaAvaliacao> conferido = votacoes.ConferirParecerFinal(Pedido(votacoes, numero: 7));

        CodigosDe(conferido.Errors).Should().Equal(Codigos.EmCurso);
        votacoes.SentidoDaDecisao.Should().BeNull();
    }

    [Fact]
    public void ConferirParecerFinal_SemMaioriaEComNovaVotacao_AindaEstaEmCurso()
    {
        AvaliacaoEmVotacaoDeTeste teste = new(QuatroVotamComNovaVotacao);
        teste.Votar(teste.Presidencia);
        teste.Votar(teste.Vice);
        teste.Votar(teste.Integrante, Informado("DESFAVORAVEL"));
        teste.Votar(teste.OutrosIntegrantes[0], Informado("DESFAVORAVEL"));
        VotacoesDaAvaliacao votacoes = teste.Votacoes;

        CodigosDe(votacoes.RecusasParaRegistrarParecer(Pedido(votacoes))).Should().Equal(Codigos.EmCurso);
    }

    [Fact]
    public void ConferirParecerFinal_NumeroDeOutraVotacao_Recusa()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;

        CodigosDe(votacoes.RecusasParaRegistrarParecer(Pedido(votacoes, numero: 2))).Should().Equal(Codigos.NumeroEncerrado);
    }

    [Fact]
    public void ConferirParecerFinal_MotivoDoSentidoContrario_Recusa()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida("DESFAVORAVEL").Votacoes;

        Result<VotacaoDaAvaliacao> conferido = votacoes.ConferirParecerFinal(Pedido(votacoes));

        CodigosDe(conferido.Errors).Should().Equal(ParecerDaBancaErrorCodes.MotivoInvalido);
    }

    [Fact]
    public void ConferirParecerFinal_VariasRecusas_SaemJuntasENaOrdem()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida("DESFAVORAVEL").Votacoes;
        ParecerFinalInformado informado = Parecer(null, Guid.CreateVersion7(), new string('1', 21));

        IReadOnlyList<FieldError> recusas =
            votacoes.RecusasParaRegistrarParecer(Pedido(votacoes, informado, numero: 2, daSituacao: Publicado));

        CodigosDe(recusas).Should().Equal(CodigosDeValidacao.Obrigatorio, CodigosDeValidacao.Tamanho,
            ParecerDaBancaErrorCodes.MotivoInvalido, Publicado.Error.Code, Codigos.NumeroEncerrado);
    }

    [Fact]
    public void ConferirParecerFinal_ResultadoFavoravelComTudoErrado_SaemTodasAsRecusas()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;
        ParecerFinalInformado informado = Parecer(null, MotivoDesfavoravel, " ", new string('1', 21), "9\n2", "3.8 a)", "3.8 A)");

        IReadOnlyList<FieldError> recusas = votacoes.RecusasParaRegistrarParecer(Pedido(votacoes, informado, daSituacao: Publicado));

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("fundamentacao", CodigosDeValidacao.Obrigatorio),
            ("itensDoEdital[0]", CodigosDeValidacao.Obrigatorio),
            ("itensDoEdital[1]", CodigosDeValidacao.Tamanho),
            ("itensDoEdital[2]", CodigosDeValidacao.Formato),
            ("itensDoEdital[4]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
            (Publicado.Field, Publicado.Error.Code),
            ("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos),
            ("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void ConferirParecerFinal_MotivoDoSentidoContrario_SoSeConfereNaVotacaoCerta(int numero, bool conferido)
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida("DESFAVORAVEL").Votacoes;

        IReadOnlyList<FieldError> recusas = votacoes.RecusasParaRegistrarParecer(
            Pedido(votacoes, Parecer(fundamentacao: null), numero, daSituacao: Publicado));

        CodigosDe(recusas).Should().Equal(
            CodigosDeValidacao.Obrigatorio, Publicado.Error.Code,
            conferido ? ParecerDaBancaErrorCodes.MotivoInvalido : Codigos.NumeroEncerrado);
    }

    [Fact]
    public void ConferirParecerFinal_ComAVotacaoAberta_JuntaAsOutrasRecusas()
    {
        VotacoesDaAvaliacao votacoes = _teste.Votacoes;

        IReadOnlyList<FieldError> recusas = votacoes.RecusasParaRegistrarParecer(
            Pedido(votacoes, Parecer(fundamentacao: null, MotivoDesfavoravel), daSituacao: Publicado));

        CodigosDe(recusas).Should().Equal(CodigosDeValidacao.Obrigatorio, Publicado.Error.Code, Codigos.EmCurso);
    }

    [Fact]
    public void ConferirParecerFinal_IgualAoVigente_Recusa()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida("DESFAVORAVEL").Votacoes;
        ParecerVigente vigente = Registrar(votacoes, Indeferimento("9.14", "10.2"), SentidoDoMotivo.Desfavoravel);

        Result<VotacaoDaAvaliacao> conferido = votacoes.ConferirParecerFinal(
            Pedido(votacoes, Indeferimento("10.2", "9.14"), vigente: vigente));

        CodigosDe(conferido.Errors).Should().Equal(ParecerDaBancaErrorCodes.Repetido);
    }

    [Theory]
    [InlineData("Outro texto.", null)]
    [InlineData("Os documentos atendem ao edital.", "9.14")]
    public void ConferirParecerFinal_ComTextoOuItemCorrigido_AceitaOutroParecerDaMesmaVotacao(string fundamentacao, string? item)
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida("DESFAVORAVEL").Votacoes;
        ParecerVigente vigente = Registrar(votacoes, Indeferimento(), SentidoDoMotivo.Desfavoravel);
        ParecerFinalInformado corrigido = Parecer(fundamentacao, MotivoDesfavoravel, item is null ? [] : [item]);

        votacoes.ConferirParecerFinal(Pedido(votacoes, corrigido, vigente: vigente)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ConferirParecerFinal_MesmoTextoDepoisDeLerOutroEnvio_Aceita()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;
        ParecerVigente vigente = Registrar(votacoes, Parecer());

        Result<VotacaoDaAvaliacao> conferido = votacoes.ConferirParecerFinal(
            Pedido(votacoes, vigente: vigente, lidos: [.. Comprovantes, Guid.CreateVersion7()]));

        conferido.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ConferirParecerFinal_RepetidoComOutraRecusa_NaoAvisaARepeticao()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;
        ParecerVigente vigente = Registrar(votacoes, Parecer());

        IReadOnlyList<FieldError> recusas =
            votacoes.RecusasParaRegistrarParecer(Pedido(votacoes, vigente: vigente, daSituacao: Publicado));

        CodigosDe(recusas).Should().Equal(Publicado.Error.Code);
    }

    [Fact]
    public void ConferirParecerFinal_SemRecusaESemOParecerPreparado_Falha()
    {
        VotacoesDaAvaliacao votacoes = _teste.Decidida().Votacoes;
        PedidoDeParecerFinal semPreparo = Pedido(votacoes) with { Preparado = null };

        FluentActions.Invoking(() => votacoes.ConferirParecerFinal(semPreparo)).Should().Throw<InvalidOperationException>();
    }

    private static ParecerFinalInformado Indeferimento(params string?[] itensDoEdital) =>
        Parecer(motivo: MotivoDesfavoravel, itensDoEdital: itensDoEdital);

    private ParecerVigente Registrar(
        VotacoesDaAvaliacao votacoes, ParecerFinalInformado informado, SentidoDoMotivo sentido = SentidoDoMotivo.Favoravel)
    {
        ParecerFinalPreparado preparado = Preparado(informado, sentido);
        ParecerDaBanca registro = _avaliacao.ConcluirPelaVotacao(votacoes.Encerradas.Single(), _teste.Presidencia, preparado,
            Comprovantes, null, CadastroConcluidoDeTeste.Instante);
        return new(registro, preparado.EmClaro);
    }
}
