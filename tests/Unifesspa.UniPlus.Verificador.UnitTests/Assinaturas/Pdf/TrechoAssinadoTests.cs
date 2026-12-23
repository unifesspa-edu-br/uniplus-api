namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>O que o ByteRange de cada assinatura precisa cobrir.</summary>
public sealed class TrechoAssinadoTests
{
    [Fact(DisplayName = "O trecho assinado começa no primeiro byte do arquivo")]
    public void ComecoDiferenteDeZero_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("/ByteRange[0 ", "/ByteRange[1 ")
            .ComTrecho(static trecho => trecho with { Ate = trecho.Ate - 1 })).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "Fica de fora do trecho exatamente o bloco da assinatura, com os sinais que o delimitam")]
    [InlineData(-1, 0)]
    [InlineData(1, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void VaoDiferenteDoBloco_ERecusado(int ate, int desde) => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(assinatura => assinatura.ComTrecho(trecho => (trecho.Ate + ate, trecho.Desde + desde, trecho.Tamanho - desde)))
        .DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "O trecho da última assinatura vai até o último byte do arquivo, e não além")]
    [InlineData(-1)]
    [InlineData(-7)]
    [InlineData(1)]
    public void FimDaUltima_EODoArquivo(int diferenca) => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(assinatura => assinatura.ComTrecho(trecho => trecho with { Tamanho = trecho.Tamanho + diferenca }))
        .DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "O trecho de uma assinatura anterior pode deixar de fora só a quebra de linha depois do %%EOF, e ela inteira")]
    [InlineData("\n", 0, true)]
    [InlineData("\n", -1, true)]
    [InlineData("\n", -2, false)]
    [InlineData("\n", 1, false)]
    [InlineData("\r\n", 0, true)]
    [InlineData("\r\n", -1, false)]
    [InlineData("\r\n", -2, true)]
    public void FimDaAnterior_PodeSerAntesDaQuebraDeLinha(string fim, int diferenca, bool aceita)
    {
        DocumentoAssinadoBuilder documento = new DocumentoAssinadoBuilder()
            .ComAssinatura(assinatura => assinatura.NaRevisao(revisao => revisao.ComTexto(LugarNaRevisao.DepoisDoEof, fim))
                .ComTrecho(trecho => trecho with { Tamanho = trecho.Tamanho + diferenca }))
            .ComAssinatura();

        if (aceita)
        {
            documento.DeveAceitar(2);
            return;
        }

        documento.DeveRecusarPelaAlteracao(1);
    }

    [Fact(DisplayName = "O arquivo pode terminar no %%EOF, sem quebra de linha")]
    public void ArquivoSemQuebraDeLinhaNoFim_EAceito() => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(static a => a.NaRevisao(static revisao => revisao.ComTexto(LugarNaRevisao.DepoisDoEof, string.Empty)))
        .DeveAceitar(2);

    [Fact(DisplayName = "O bloco que fica de fora é o da própria assinatura, e não o de outra")]
    public void BlocoDeOutraAssinatura_ERecusado()
    {
        TrechoAssinado primeira = new DocumentoAssinadoBuilder().ComAssinatura().Conferir().Assinaturas.Should().ContainSingle().Subject.Trecho;

        new DocumentoAssinadoBuilder().ComAssinatura().ComAssinatura(assinatura => assinatura.ComTrecho(trecho => (
            primeira.FimDaPrimeiraParte,
            primeira.ComecoDaSegundaParte,
            trecho.Desde + trecho.Tamanho - primeira.ComecoDaSegundaParte))).DeveRecusarPelaAlteracao(2);
    }

    [Fact(DisplayName = "O trecho que passa do fim do arquivo é recusado, por maior que seja o número")]
    public void TrechoAcimaDoMaiorInteiro_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.ComTrecho(static trecho => trecho with { Tamanho = int.MaxValue }))
        .DeveRecusarPelaAlteracao(1);
}
