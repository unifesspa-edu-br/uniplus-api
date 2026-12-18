namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class PedidoDaDecisaoTests
{
    private static readonly Guid Inscricao = Guid.NewGuid();
    private static PedidoDaDecisao Pedido(string? resultado = "INDEFERIDA", IReadOnlyList<Guid>? ids = null, string? texto = null) =>
        PedidoDaDecisao.De(resultado, Guid.Empty, ids ?? [Inscricao], texto);

    [Fact]
    public void RecusasDaDeclaracao_ResultadoInvalido_RecusaResultado() =>
        Pedido("outro").RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido);

    [Fact]
    public void RecusasDaDeclaracao_SemInscricoes_RecusaLista() =>
        Pedido(ids: []).RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.SemInscricoes);

    [Fact]
    public void RecusasDaDeclaracao_LoteAcimaDoLimite_RecusaLote() =>
        Pedido("DEFERIDA", Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray()).RecusasDaDeclaracao()
            .Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite);

    [Fact]
    public void RecusasDaDeclaracao_InscricoesRepetidas_ApontaOcorrenciasPosteriores() =>
        Pedido("DEFERIDA", [Inscricao, Inscricao, Guid.NewGuid(), Inscricao]).RecusasDaDeclaracao()
            .Select(x => (x.Field, x.Error.Code)).Should().Equal(("inscricaoIds[1]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas), ("inscricaoIds[3]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas));

    [Fact]
    public void RecusasDaDeclaracao_IndeferimentoEmLote_RecusaLote() =>
        Pedido(ids: [Inscricao, Guid.NewGuid()]).RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.IndeferimentoEmLote);

    [Fact]
    public void RecusasDaDeclaracao_TextoNoDeferimento_RecusaTexto() =>
        Pedido("DEFERIDA", texto: " ").RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento);

    [Theory]
    [InlineData(" ")]
    [InlineData("")]
    public void RecusasDaDeclaracao_TextoEmBranco_RecusaTexto(string texto) =>
        Pedido(texto: texto).RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.TextoInvalido);

    [Fact]
    public void RecusasDaDeclaracao_TextoAcimaDoLimite_RecusaTexto() =>
        Pedido(texto: new string('a', 501)).RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.TextoInvalido);

    [Fact]
    public void RecusasDaDeclaracao_RecusasIndependentes_PreservaOrdem()
    {
        Guid[] ids = Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid()).Append(Inscricao).Append(Inscricao).ToArray();
        Pedido("invalido", ids, " ").RecusasDaDeclaracao().Select(x => (x.Field, x.Error.Code)).Should().Equal(
            ("resultado", ParecerDaInscricaoErrorCodes.ResultadoDaDecisaoInvalido),
            ("inscricaoIds", ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite),
            ("inscricaoIds[1001]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas),
            ("textoComplementar", ParecerDaInscricaoErrorCodes.TextoInvalido));
    }

    [Fact]
    public void RecusasDaDeclaracao_TextoAusente_NaoRecusa() => Pedido("DEFERIDA").RecusasDaDeclaracao().Should().BeEmpty();

    [Fact]
    public void RecusasDaDeclaracao_MilInscricoes_AceitaLimite() =>
        Pedido("DEFERIDA", Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid()).ToArray()).RecusasDaDeclaracao().Should().BeEmpty();

    [Fact]
    public void De_ListaNula_RecusaSemInscricoes() =>
        PedidoDaDecisao.De("DEFERIDA", Guid.Empty, null, null).RecusasDaDeclaracao().Select(x => x.Error.Code).Should().Equal(ParecerDaInscricaoErrorCodes.SemInscricoes);

    [Fact]
    public void De_ResultadoComEspacosEMinusculas_InterpretaCodigo() =>
        Pedido(" indeferida ").Resultado.Should().Be(ResultadoDaDecisaoDaHomologacao.Indeferida);

    [Fact]
    public void TextoParaGravar_TextoValido_CriaTextoSensivel() =>
        Pedido(texto: "justificativa").TextoParaGravar().Should().NotBeNull();
}
