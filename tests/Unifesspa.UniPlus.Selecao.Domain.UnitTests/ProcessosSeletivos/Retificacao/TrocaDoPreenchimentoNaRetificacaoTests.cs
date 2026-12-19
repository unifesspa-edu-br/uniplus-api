namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class TrocaDoPreenchimentoNaRetificacaoTests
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
    public void Conferir_PreenchimentoPublicado_RecusaComOrientacao() =>
        Conferir(new(false, true, false), "/preenchimentoDasVagas").Should().ContainSingle().Which.Error.Message
            .Should().Contain("já publicado");

    [Fact]
    public void Conferir_SemVersao_RecusaTroca() =>
        Conferir(null, "/ordemDeRemanejamento", "/preenchimentoDasVagas").Should().HaveCount(2);
}
