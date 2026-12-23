namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>O que o formulário do PDF pode ter e o que muda nele a cada assinatura.</summary>
public sealed class FormularioDasAssinaturasTests
{
    private const string TextoPadrao = "/DA(/Helv 0 Tf 0 g )";
    private const string Fontes = "<</Helv @helvetica/ZaDb @zapf>>";
    private const string Helvetica = "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Name/Helv/Encoding/WinAnsiEncoding>>";

    [Theory(DisplayName = "O formulário só acrescenta o campo novo, no fim, e só tem as chaves previstas")]
    [InlineData("/SigFlags 3", "")]
    [InlineData("/SigFlags 3", "/SigFlags 1")]
    [InlineData("/SigFlags 3", "/SigFlags(3)")]
    [InlineData("/SigFlags 3", "/SigFlags 7 0 R")]
    [InlineData("/SigFlags 3", "/SigFlags 3/NeedAppearances true")]
    [InlineData("/SigFlags 3", "/SigFlags 3/XFA(a)")]
    [InlineData("/SigFlags 3", "/SigFlags 3/CO[]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields 16 0 R")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[16 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[16 0 R 10 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 10 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 7 0 R 16 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 16 1 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 16 0 R 16 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 18 0 R]")]
    [InlineData("/Fields [10 0 R 16 0 R]", "/Fields[10 0 R 7 0 R]")]
    [InlineData("/AcroForm <</Fields [10 0 R 16 0 R]/SigFlags 3>>", "/AcroForm null")]
    public void Formulario_SoAcrescentaOCampo(string de, string para) => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(assinatura => assinatura.Trocar(de, para)).DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "As mesmas regras valem quando o formulário e a lista de campos estão em objeto separado")]
    [InlineData("[10 0 R 18 0 R]", "[18 0 R]")]
    [InlineData("[10 0 R 18 0 R]", "null")]
    [InlineData("[10 0 R 18 0 R]", "[10 0 R 18 0 R 7 0 R]")]
    public void FormularioSeparado_SoAcrescentaOCampo(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Separando("AcroForm", "Fields"))
        .ComAssinatura(assinatura => assinatura.NaPagina(2).Trocar(de, para)).DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "O indicador em objeto separado continua no formulário e não é gravado de novo")]
    [InlineData("/SigFlags 15 0 R", "")]
    [InlineData("/SigFlags 15 0 R", "/SigFlags 7 0 R")]
    [InlineData("/SigFlags 15 0 R", "/SigFlags 15 1 R")]
    [InlineData("", "", "1")]
    [InlineData("", "", "3")]
    public void IndicadorSeparado_NaoMuda(string de, string para, string? gravado = null) => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Separando("SigFlags"))
        .ComAssinatura(assinatura => _ = gravado is null
            ? assinatura.Trocar(de, para)
            : assinatura.NaRevisao(revisao => revisao.ComObjeto(15, gravado))).DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "O texto padrão tem a fonte, o tamanho e, se houver, a cor")]
    [InlineData("/DA(/Helv 0 Tf)")]
    [InlineData("/DA(/ZaDb 10.5 Tf 0.5 g)")]
    [InlineData("/DA(/Helv  0  Tf  0 .5 1.0  rg )")]
    public void TextoPadraoPrevisto_EAceito(string textoPadrao) => ComFontes(TextoPadrao, textoPadrao).DeveAceitar(1);

    [Theory(DisplayName = "O texto padrão com qualquer outra coisa é recusado")]
    [InlineData("")]
    [InlineData("/DA/Helv")]
    [InlineData("/DA()")]
    [InlineData("/DA(/Helv 0)")]
    [InlineData("/DA(0 Tf)")]
    [InlineData("/DA(/Outra 0 Tf)")]
    [InlineData("/DA(/Helv -1 Tf)")]
    [InlineData("/DA(/Helv 0 Tf 0 0 g)")]
    [InlineData("/DA(/Helv 0 Tf 0 0 rg)")]
    [InlineData("/DA(/Helv 0 Tf 0 0 0 1 k)")]
    [InlineData("/DA(/Helv 0 Tf 0 g 3 Tr)")]
    [InlineData("/DA(q /Helv 0 Tf)")]
    [InlineData("/DA(/Helv 0 Tf\n)")]
    public void TextoPadraoForaDoPrevisto_ERecusado(string textoPadrao) => ComFontes(TextoPadrao, textoPadrao).DeveRecusarPelaAlteracao(1);

    [Fact(DisplayName = "O texto padrão fora da forma é recusado também quando há fonte sem nome")]
    public void FonteSemNome_NaoDispensaAForma() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.ComFontes()
            .Trocar(Fontes, "<</ @helvetica/ZaDb @zapf>>").Trocar(TextoPadrao, "/DA(0 Tf)")).DeveRecusarPelaAlteracao(1);

    [Fact(DisplayName = "O texto padrão pode ter 64 bytes, e não um a mais")]
    public void TextoPadrao_VaiAte64Bytes()
    {
        ComFontes(TextoPadrao, $"/DA({"/Helv 0 Tf".PadRight(64)})").DeveAceitar(1);
        ComFontes(TextoPadrao, $"/DA({"/Helv 0 Tf".PadRight(65)})").DeveRecusarPelaAlteracao(1);
    }

    [Theory(DisplayName = "As fontes são só a Helvetica e a ZapfDingbats, em objetos separados ou não")]
    [InlineData("<</Font @fontes>>", "<</Font<</Helv @helvetica/ZaDb @zapf>>>>", "@fontes")]
    [InlineData(Fontes, "<</Helv<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>/ZaDb @zapf>>", "@helvetica")]
    [InlineData(Fontes, "<</Helv @helvetica>>", "@zapf")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/PDFDocEncoding>>", null)]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Name/F1>>", null)]
    public void FontesPrevistas_SaoAceitas(string de, string para, string? semUso) => new DocumentoAssinadoBuilder()
        .ComAssinatura(assinatura =>
        {
            assinatura.ComFontes().Trocar(de, para);
            _ = semUso is null ? assinatura : assinatura.SemObjeto(semUso[1..]);
        }).ComAssinatura().DeveAceitar(2);

    [Theory(DisplayName = "Os recursos do texto padrão só têm essas fontes, sem nada que mude o desenho das letras")]
    [InlineData("<</Font @fontes>>", "null")]
    [InlineData("<</Font @fontes>>", "<<>>")]
    [InlineData("<</Font @fontes>>", "<</XObject @fontes>>")]
    [InlineData("<</Font @fontes>>", "<</Font @fontes/Encoding<<>>>>")]
    [InlineData("<</Font @fontes>>", "@fontes")]
    [InlineData(Fontes, "<<>>")]
    [InlineData(Fontes, "<</Helv @helvetica/ZaDb null>>")]
    [InlineData(Fontes, "<</Helv @helvetica/ZaDb @zapf/Outra<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>>>")]
    [InlineData(Fontes, "<</Helv @helvetica/ZaDb @zapf/Outra @helvetica>>")]
    [InlineData(Helvetica, "<</Subtype/Type1/BaseFont/Helvetica>>")]
    [InlineData(Helvetica, "<</Type/Font/BaseFont/Helvetica>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/TrueType/BaseFont/Helvetica>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont(Helvetica)>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Courier>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/ZapfDingbats>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Name(Helv)>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/Outra>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding<</Differences[1/a]>>>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/FontDescriptor<<>>>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Widths[1]>>")]
    [InlineData(Helvetica, "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/ToUnicode null>>")]
    public void FontesForaDoPrevisto_SaoRecusadas(string de, string para) => ComFontes(de, para).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "O texto padrão e as fontes entram sempre juntos")]
    [InlineData("/DR 15 0 R", "")]
    [InlineData(TextoPadrao, "")]
    public void TextoPadraoSemFontesOuOContrario_ERecusado(string de, string para) => ComFontes(de, para).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "Depois de entrarem, o texto padrão e as fontes não mudam nem saem")]
    [InlineData(TextoPadrao, "/DA(/Helv 9 Tf 0 g )")]
    [InlineData(TextoPadrao, "")]
    [InlineData("/DR 15 0 R", "")]
    [InlineData("/DR 15 0 R", "/DR 16 0 R")]
    [InlineData("/DR 15 0 R", "/DR<</Font 16 0 R>>")]
    [InlineData(TextoPadrao + "/DR 15 0 R", "")]
    public void TextoPadraoMudadoDepois_ERecusado(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.ComFontes()).ComAssinatura(assinatura => assinatura.Trocar(de, para))
        .DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "Os objetos das fontes não são gravados de novo, nem iguais")]
    [InlineData(15, "<</Font 16 0 R>>")]
    [InlineData(16, "<</Helv 17 0 R/ZaDb 18 0 R>>")]
    [InlineData(17, Helvetica)]
    public void FonteGravadaDeNovo_ERecusada(int numero, string valor) => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.ComFontes())
        .ComAssinatura(assinatura => assinatura.NaRevisao(revisao => revisao.ComObjeto(numero, valor))).DeveRecusarPelaAlteracao(2);

    [Fact(DisplayName = "O texto padrão e as fontes entram uma vez só")]
    public void SegundoTextoPadrao_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.ComFontes()).ComAssinatura(static assinatura => assinatura.ComFontes())
        .DeveRecusarPelaAlteracao(2);

    [Fact(DisplayName = "Os valores vão até 32 níveis, contados os que estão em outros objetos da revisão")]
    public void Niveis_VaoAte32()
    {
        ComIndicador(static revisao => revisao.ComObjeto(100, Aninhado(29, "1"))).DeveRecusarPelaAlteracao(1);
        ComIndicador(static revisao => revisao.ComObjeto(100, Aninhado(30, "1"))).DeveRecusarPelaForma(1);
        ComIndicador(static revisao => Enumerable.Range(100, 150).ToList()
            .ForEach(numero => revisao.ComObjeto(numero, Aninhado(32, $"{numero + 1} 0 R")))).DeveRecusarPelaForma(1);

        static string Aninhado(int niveis, string valor) => $"{new string('[', niveis)}{valor}{new string(']', niveis)}";

        static DocumentoAssinadoBuilder ComIndicador(Action<RevisaoEscritaBuilder> objetos) => new DocumentoAssinadoBuilder()
            .ComAssinatura(assinatura => assinatura.Trocar("/SigFlags 3", "/SigFlags 100 0 R").NaRevisao(objetos));
    }

    [Fact(DisplayName = "O carimbo não usa os objetos das fontes")]
    public void FonteNoCarimbo_ERecusada() => ComFontes("/DecodeParms @parametros", "/DecodeParms @zapf").DeveRecusarPelaForma(1);

    private static DocumentoAssinadoBuilder ComFontes(string de, string para) =>
        new DocumentoAssinadoBuilder().ComAssinatura(assinatura => assinatura.ComFontes().Trocar(de, para));
}
