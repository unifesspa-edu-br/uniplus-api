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

/// <summary>A decisão no sentido apurado, o motivo que ela aceita, as recusas e o que muda no julgamento decidido.</summary>
public sealed class DecisaoDeRecursoTests
{
    private const int DentroDoPrazo = 0;
    private readonly JulgamentoDeTeste _teste = new();

    private static IEnumerable<string> CodigosDe<T>(Result<T> resultado) => resultado.Errors.Select(erro => erro.Error.Code);

    private static void VotarEEncerrar(JulgamentoDeTeste teste, SentidoDoMotivo sentido)
    {
        teste.Propor();
        teste.EncerrarVotacao(sentido);
    }

    private static JulgamentoDeTeste DaClassificacao() => new(tipo: TipoMotivoDeDecisao.Classificacao);

    [Theory]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, Favoravel)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, Desfavoravel)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, Desfavoravel)]
    public void Decidir_SegueOSentidoApurado(TipoMotivoDeDecisao materia, SentidoDoMotivo sentido)
    {
        JulgamentoDeTeste teste = new(tipo: materia);
        VotarEEncerrar(teste, sentido);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(sentido);

        DecisaoDeRecurso decisao = teste.Decidir(teste.Pedido(motivo), [motivo]).Value!;

        decisao.Sentido.Should().Be(sentido);
        teste.Julgamento.Decisao.Should().BeSameAs(decisao);
    }

    [Fact]
    public void Decidir_GuardaAPropostaAVotacaoEQuemDecidiu()
    {
        VotarEEncerrar(_teste, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);
        JulgamentoDeRecurso julgamento = _teste.Julgamento;

        DecisaoDeRecurso decisao = _teste.Decidir(_teste.Pedido(motivo), [motivo], dia: 3).Value!;

        (decisao.JulgamentoId, decisao.PropostaId, decisao.VotacaoId)
            .Should().Be((julgamento.Id, julgamento.PropostaAtual!.Id, julgamento.PropostaAtual.Votacao!.Id));
        julgamento.Propostas.Single(proposta => proposta.Id == decisao.PropostaId).EncaminhamentoId.Should().Be(julgamento.EncaminhamentoAtual!.Id);
        (decisao.DecididaPorEmissor, decisao.DecididaPorContaId, decisao.DecididaEm).Should().Be(("emissor", "presidencia", BancaDeTeste.Dia(3)));
        decisao.MotivoId.Should().Be(motivo.MotivoDeDecisaoOrigemId);
        decisao.Justificativa.Should().BeSameAs(JulgamentoDeTeste.JustificativaCifrada);
    }

    [Fact]
    public void Decidir_ComBancaIncompletaDepoisDoEncerramento_Aceita()
    {
        VotarEEncerrar(_teste, Favoravel);
        _teste.Banca.Revogar(_teste.Vice, 3);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);

        _teste.Decidir(_teste.Pedido(motivo), [motivo], dia: 4).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Decidir_FavoravelSemMelhora_RecusaENaoConclui()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        VotarEEncerrar(teste, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Favoravel);

        CodigosDe(teste.Decidir(teste.Pedido(motivo), [motivo])).Should().Equal(Codigos.DeferimentoSemMelhora);
        teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_MotivoDeOutroTipoOuDeOutroLugar_Recusa()
    {
        VotarEEncerrar(_teste, Favoravel);
        MotivoDeDecisaoDoProcesso deOutroTipo = _teste.Motivo(Favoravel, TipoMotivoDeDecisao.HomologacaoDasInscricoes);
        MotivoDeDecisaoDoProcesso deOutroLugar = _teste.Motivo(Favoravel, lugar: LugarDaDecisao.DaFase(Guid.CreateVersion7()));

        CodigosDe(_teste.Decidir(_teste.Pedido(deOutroTipo), [deOutroTipo])).Should().Equal(Codigos.MotivoNaoAceito);
        CodigosDe(_teste.Decidir(_teste.Pedido(deOutroLugar), [deOutroLugar])).Should().Equal(Codigos.MotivoNaoAceito);
    }

    [Fact]
    public void Decidir_MotivoForaDaListaDeOutroSentidoOuNaoInformado_Recusa()
    {
        VotarEEncerrar(_teste, Favoravel);
        MotivoDeDecisaoDoProcesso desfavoravel = _teste.Motivo(Desfavoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(_teste.Motivo(Favoravel)), [desfavoravel])).Should().Equal(Codigos.MotivoNaoAceito);
        CodigosDe(_teste.Decidir(_teste.Pedido(desfavoravel), [desfavoravel])).Should().Equal(Codigos.MotivoIncoerente);
        CodigosDe(_teste.Decidir(_teste.Pedido(null), [desfavoravel])).Should().Equal(Codigos.MotivoNaoInformado);
        CodigosDe(_teste.Decidir(_teste.Pedido(null) with { MotivoId = Guid.Empty }, [desfavoravel])).Should().Equal(Codigos.MotivoNaoInformado);
    }

    [Fact]
    public void Decidir_FavoravelSemMelhora_TodasAsRecusasSaemNaOrdem()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        VotarEEncerrar(teste, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Desfavoravel);

        CodigosDe(teste.Decidir(teste.Pedido(motivo, justificativa: null), [motivo], DentroDoPrazo)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.DeferimentoSemMelhora, Codigos.MotivoIncoerente, Codigos.JustificativaInvalida);
    }

    [Fact]
    public void Decidir_JulgamentoConcluido_TodasAsRecusasSaemNaOrdemEADecisaoNaoMuda()
    {
        DecisaoDeRecurso decisao = _teste.Concluir();
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Desfavoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(motivo, justificativa: null), [motivo], DentroDoPrazo)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.JulgamentoConcluido, Codigos.MotivoIncoerente, Codigos.JustificativaInvalida);
        _teste.Julgamento.Decisao.Should().BeSameAs(decisao);
    }

    [Fact]
    public void Decidir_VotacaoEmCurso_ConfereOMotivoMasNaoOSentidoDele()
    {
        _teste.Propor();
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Desfavoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(motivo, justificativa: null), [motivo], DentroDoPrazo)).Should().Equal(
            Codigos.PrazoEmCurso, Codigos.VotacaoEmCurso, Codigos.JustificativaInvalida);
        CodigosDe(_teste.Decidir(_teste.Pedido(motivo), [])).Should().Equal(Codigos.VotacaoEmCurso, Codigos.MotivoNaoAceito);
    }

    [Fact]
    public void Decidir_SemPropostaOuComOutra_ConfereSoOQueNaoDependeDela()
    {
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Desfavoravel);
        CodigosDe(_teste.Decidir(_teste.Pedido(null, justificativa: null), [motivo])).Should().Equal(
            Codigos.VotoSemProposta, Codigos.MotivoNaoInformado, Codigos.JustificativaInvalida);

        VotarEEncerrar(_teste, Favoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(motivo) with { PropostaId = Guid.CreateVersion7() }, [motivo])).Should().Equal(Codigos.PropostaMudou);
    }

    [Fact]
    public void Decidir_Desfavoravel_GuardaOsItensDoEditalNaOrdemInformada()
    {
        VotarEEncerrar(_teste, Desfavoravel);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Desfavoravel);

        DecisaoDeRecurso decisao = _teste.Decidir(_teste.Pedido(motivo) with { ItensDoEdital = [" 9.2.1 ", "3.8"] }, [motivo]).Value!;

        decisao.ItensDoEdital.Should().Equal("9.2.1", "3.8");
    }

    [Theory]
    [InlineData(Favoravel)]
    [InlineData(Desfavoravel)]
    public void Decidir_ComListaDeItensVazia_Aceita(SentidoDoMotivo sentido)
    {
        VotarEEncerrar(_teste, sentido);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(sentido);

        DecisaoDeRecurso decisao = _teste.Decidir(_teste.Pedido(motivo) with { ItensDoEdital = [] }, [motivo]).Value!;

        decisao.ItensDoEdital.Should().BeEmpty();
    }

    [Fact]
    public void Decidir_FavoravelComItens_RecusaNoCampoDosItensENaoConclui()
    {
        VotarEEncerrar(_teste, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);

        Result<DecisaoDeRecurso> resultado = _teste.Decidir(_teste.Pedido(motivo) with { ItensDoEdital = ["3.8"] }, [motivo]);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos));
        _teste.Julgamento.Decisao.Should().BeNull();
    }

    [Fact]
    public void Decidir_ComItens_AsRecusasSaemEntreAsDoMotivoEAsDaJustificativa()
    {
        JulgamentoDeTeste teste = DaClassificacao();
        VotarEEncerrar(teste, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = teste.Motivo(Desfavoravel);
        PedidoDeDecisao pedido = teste.Pedido(motivo, justificativa: null) with { ItensDoEdital = ["3.8", " "] };

        Result<DecisaoDeRecurso> resultado = teste.Decidir(pedido, [motivo], DentroDoPrazo);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, Codigos.PrazoEmCurso),
            (null, Codigos.DeferimentoSemMelhora),
            ("motivoId", Codigos.MotivoIncoerente),
            ("itensDoEdital[1]", CodigosDeValidacao.Obrigatorio),
            ("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos),
            ("justificativa", Codigos.JustificativaInvalida));
    }

    [Fact]
    public void Decidir_VotacaoEmCursoComItens_NaoDizSeOResultadoOsAdmite()
    {
        _teste.Propor();
        _teste.Votar(_teste.Presidencia, Favoravel);
        _teste.Votar(_teste.Integrante, Favoravel);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(Favoravel);

        CodigosDe(_teste.Decidir(_teste.Pedido(motivo) with { ItensDoEdital = ["3.8"] }, [motivo]))
            .Should().Equal(Codigos.VotacaoEmCurso);
    }

    [Fact]
    public void JulgamentoConcluido_NaoSeEncaminhaNemRecebeProposta()
    {
        _teste.Concluir();
        EncaminhamentoDoRecurso atual = _teste.Julgamento.EncaminhamentoAtual!;

        CodigosDe(_teste.Julgamento.Encaminhar(atual.BancaId, atual.VersaoRegenteId, BancaDeTeste.Dia(3)))
            .Should().Equal(Codigos.JulgamentoConcluido);
        CodigosDe(_teste.RegistrarProposta()).Should().Equal(Codigos.JulgamentoConcluido, Codigos.VotacaoEncerrada);
    }

    [Fact]
    public void Receber_JulgamentoConcluido_Lanca()
    {
        _teste.Concluir();
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(_teste.Julgamento);

        FluentActions.Invoking(() => _teste.Julgamento.Receber(recorrida)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AbrirSeguinte_DepoisDaDecisao_ReferenciaOAnteriorSobreAMesmaDecisaoContestada()
    {
        _teste.Concluir();
        JulgamentoDeRecurso anterior = _teste.Julgamento;

        JulgamentoDeRecurso seguinte = anterior.AbrirSeguinte(BancaDeTeste.Dia(5));

        seguinte.Id.Should().NotBe(anterior.Id);
        seguinte.AnteriorId.Should().Be(anterior.Id);
        anterior.AnteriorId.Should().BeNull();
        (seguinte.ProcessoSeletivoId, seguinte.InscricaoId, seguinte.Contestada, seguinte.AbertoEm)
            .Should().Be((anterior.ProcessoSeletivoId, anterior.InscricaoId, anterior.Contestada, BancaDeTeste.Dia(5)));
        seguinte.Decisao.Should().BeNull();
        seguinte.EncaminhamentoAtual.Should().BeNull();
    }

    [Fact]
    public void AbrirSeguinte_SemDecisao_Lanca() =>
        FluentActions.Invoking(() => _teste.Julgamento.AbrirSeguinte(BancaDeTeste.Dia(5))).Should().Throw<InvalidOperationException>();

    [Fact(DisplayName = "O texto do pedido de decisão não mostra o motivo, que revela o resultado, nem a justificativa")]
    public void Pedido_EmTexto_NaoMostraOMotivoNemAJustificativa()
    {
        var motivoId = Guid.CreateVersion7();
        PedidoDeDecisao pedido = new(Guid.CreateVersion7(), motivoId, "Justificativa fictícia do pedido.");

        pedido.ToString().Should().NotContain(motivoId.ToString()).And.NotContain("Justificativa fictícia").And.Contain(pedido.PropostaId.ToString());
    }

    [Fact(DisplayName = "O texto do pedido de decisão não mostra os itens do edital")]
    public void Pedido_EmTexto_NaoMostraOsItens()
    {
        PedidoDeDecisao pedido = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "Justificativa fictícia.", ["item fictício"]);

        pedido.ToString().Should().NotContain("item fictício");
    }
}
