namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>A exibição enviada conta para a regra de que só a seção a tem, mesmo mal formada.</summary>
public sealed class ExibicaoEnviadaNaPaginaTests
{
    private static readonly IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> CondicaoBemFormada =
        [[new CondicaoPrecondicaoInput("BAIXA_RENDA", "IGUAL", JsonSerializer.SerializeToElement(true))]];

    [Fact(DisplayName = "A exibição nula não conta como enviada")]
    public void PredicadoEnviado_Nula_NaoConta() => EntradaDeRegras.PredicadoEnviado(null).Should().BeFalse();

    [Fact(DisplayName = "A exibição sem cláusula não conta como enviada")]
    public void PredicadoEnviado_Vazia_NaoConta() => EntradaDeRegras.PredicadoEnviado([]).Should().BeFalse();

    [Fact(DisplayName = "A exibição com uma cláusula vazia conta como enviada")]
    public void PredicadoEnviado_ClausulaVazia_Conta() => EntradaDeRegras.PredicadoEnviado([[]]).Should().BeTrue();

    [Fact(DisplayName = "A exibição bem formada conta como enviada")]
    public void PredicadoEnviado_BemFormada_Conta() => EntradaDeRegras.PredicadoEnviado(CondicaoBemFormada).Should().BeTrue();

    [Fact(DisplayName = "O bloco de sistema com a exibição de cláusula vazia recusa a exibição fora de seção")]
    public void ConferirEntrada_BlocoComClausulaVazia_RecusaExibicaoForaDeSecao() =>
        FormaDaPagina.ConferirEntrada(Pagina([[]]), TipoPaginaFormulario.Bloco)
            .Select(static e => (e.Field!, e.Error.Code)).Should().Equal(("exibicao", EstruturaFormularioErrorCodes.ExibicaoForaDeSecao));

    [Fact(DisplayName = "A seção com a exibição de cláusula vazia não recusa exibição fora de seção")]
    public void ConferirEntrada_SecaoComClausulaVazia_NaoRecusa() =>
        FormaDaPagina.ConferirEntrada(Pagina([[]]), TipoPaginaFormulario.Secao).Should().BeEmpty();

    [Fact(DisplayName = "O bloco de sistema sem exibição ou com lista vazia não recusa exibição fora de seção")]
    public void ConferirEntrada_BlocoSemExibicao_NaoRecusa()
    {
        FormaDaPagina.ConferirEntrada(Pagina(null), TipoPaginaFormulario.Bloco).Should().BeEmpty();
        FormaDaPagina.ConferirEntrada(Pagina([]), TipoPaginaFormulario.Bloco).Should().BeEmpty();
    }

    [Fact(DisplayName = "O tipo não lido não confere a exibição fora de seção")]
    public void ConferirEntrada_TipoNaoLido_NaoConfereAExibicao() =>
        FormaDaPagina.ConferirEntrada(Pagina(CondicaoBemFormada), null).Should().BeEmpty();

    private static PaginaDoFormularioInput Pagina(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? exibicao) =>
        new("REVISAO", 0, "BLOCO", new ApresentacaoDaPaginaInput("Revisão", null, null), "REVISAO_E_ACEITE", exibicao);
}
