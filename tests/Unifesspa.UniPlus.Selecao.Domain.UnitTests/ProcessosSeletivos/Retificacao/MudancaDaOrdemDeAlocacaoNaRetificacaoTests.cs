namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MudancaDaOrdemDeAlocacaoNaRetificacaoTests
{
    private const string Versao = "/classificacao/regraOrdemAlocacao/versao";

    [Fact(DisplayName = "Sem resultado publicado, a retificação troca a versão da ordem de alocação")]
    public void Conferir_VersaoSemResultado_Aceita() => Conferir(new(false, true, false), Versao).Should().BeEmpty();

    [Fact(DisplayName = "Com resultado publicado, a troca da versão é recusada com o motivo próprio")]
    public void Conferir_VersaoComResultado_Recusa()
    {
        FieldError erro = Conferir(new(false, true, true), Versao).Should().ContainSingle().Which;

        erro.Field.Should().Be(Versao);
        erro.Error.Code.Should().Be(RetificacaoErrorCodes.OrdemDeAlocacaoComResultadoDaClassificacaoNaoMuda);
    }

    [Theory(DisplayName = "O resto da classificação continua sem mudar, e a recusa se soma às demais")]
    [InlineData("/classificacao/regraOrdemAlocacao/codigo")]
    [InlineData("/classificacao/regraOrdemAlocacao")]
    [InlineData("/classificacao/regraCalculo/versao")]
    [InlineData("/classificacao")]
    public void Conferir_OutroCampoDaClassificacao_Recusa(string ponteiro)
    {
        FieldError erro = Conferir(new(false, true, false), Versao, ponteiro).Should().ContainSingle().Which;

        (erro.Field, erro.Error.Code).Should().Be((ponteiro, RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact(DisplayName = "Sem a versão publicada para comparar, a troca não é aceita")]
    public void Conferir_SemVersaoPublicada_Recusa() =>
        Conferir(null, Versao).Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);

    private static IReadOnlyList<FieldError> Conferir(SituacaoDoPreenchimentoPublicado? situacao, params string[] ponteiros) =>
        AlteracoesAceitasNaRetificacao.Conferir(new([.. ponteiros.Select(static ponteiro =>
            new AlteracoesDoDocumento.Alteracao("/classificacao", null, ponteiro[1..], ponteiro, TipoDaAlteracao.CampoAlterado))]), situacao: situacao);
}
