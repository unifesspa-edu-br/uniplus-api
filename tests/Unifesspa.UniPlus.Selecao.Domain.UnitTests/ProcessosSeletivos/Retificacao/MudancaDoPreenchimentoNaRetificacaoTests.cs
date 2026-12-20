namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

public sealed class MudancaDoPreenchimentoNaRetificacaoTests
{
    private static AlteracoesDoDocumento.Alteracao Alteracao(string ponteiro) =>
        new(ponteiro, null, ponteiro[1..], ponteiro, TipoDaAlteracao.CampoAlterado);

    private static IReadOnlyList<FieldError> Conferir(SituacaoDoPreenchimentoPublicado? situacao, params string[] ponteiros) =>
        AlteracoesAceitasNaRetificacao.Conferir(new([.. ponteiros.Select(Alteracao)]), situacao: situacao);

    [Fact]
    public void Conferir_TrocaDaOrdem_Aceita() =>
        Conferir(new(true, false, false), "/ordemDeRemanejamento", "/preenchimentoDasVagas").Should().BeEmpty();

    [Fact]
    public void Conferir_OrdemSemPreenchimento_RecusaComOrientacao() =>
        Conferir(new(true, false, false), "/ordemDeRemanejamento").Should().ContainSingle().Which.Error.Message
            .Should().Contain("só sai junto");

    [Fact]
    public void Conferir_InclusaoSemOrdem_Aceita() =>
        Conferir(new(false, false, false), "/preenchimentoDasVagas").Should().BeEmpty();

    [Fact]
    public void Conferir_ItemDoPreenchimentoPublicadoSemResultado_Aceita() =>
        Conferir(new(false, true, false), "/preenchimentoDasVagas/ordemDeOcupacao").Should().BeEmpty();

    [Fact]
    public void Conferir_BlocoOmitidoSemResultado_RecusaComErroDoCongelamento()
    {
        FieldError erro = Conferir(new(false, true, false), "/preenchimentoDasVagas").Should().ContainSingle().Which;
        erro.Field.Should().Be("/preenchimentoDasVagas");
        erro.Error.Should().Be(RegrasDoPreenchimentoDasVagas.PreenchimentoNaoDeclarado());
    }

    [Fact]
    public void Conferir_PreenchimentoPublicadoComResultado_RecusaComOrientacao()
    {
        FieldError erro = Conferir(new(false, true, true), "/preenchimentoDasVagas").Should().ContainSingle().Which;
        erro.Field.Should().Be("/preenchimentoDasVagas");
        erro.Error.Code.Should().Be(RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda);
        erro.Error.Message.Should().Be("O preenchimento das vagas só muda enquanto nenhum resultado da classificação, preliminar ou definitivo, tiver sido publicado. Esse resultado já foi publicado: mantenha este campo como está na versão publicada.");
    }

    [Fact]
    public void Conferir_TrocaDaOrdemComResultado_Aceita() =>
        Conferir(new(true, false, true), "/ordemDeRemanejamento", "/preenchimentoDasVagas").Should().BeEmpty();

    [Fact]
    public void Conferir_VariosPonteirosComResultado_RecusaNaOrdem()
    {
        IReadOnlyList<FieldError> erros = Conferir(new(false, true, true), "/preenchimentoDasVagas/a", "/preenchimentoDasVagas/b");
        erros.Select(static erro => erro.Field).Should().Equal("/preenchimentoDasVagas/a", "/preenchimentoDasVagas/b");
        erros.Should().OnlyContain(static erro => erro.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda);
    }

    [Fact]
    public void Conferir_PreenchimentoEOutraAlteracao_RecusaAmbas()
    {
        IReadOnlyList<FieldError> erros = Conferir(new(false, true, true), "/preenchimentoDasVagas", "/titulo");
        erros.Select(static erro => erro.Error.Code).Should().Equal(RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda, RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }

    [Fact]
    public void Conferir_SemVersao_RecusaTroca() =>
        Conferir(null, "/ordemDeRemanejamento", "/preenchimentoDasVagas").Should().HaveCount(2);
}
