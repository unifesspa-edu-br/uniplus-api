namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>Quais objetos uma revisão pode gravar de novo e quais pode acrescentar.</summary>
public sealed class ObjetosDaRevisaoTests
{
    [Theory(DisplayName = "No catálogo, só o formulário muda")]
    [InlineData("/Lang(pt-BR)", "")]
    [InlineData("/Lang(pt-BR)", "/Lang(en)")]
    [InlineData("/Lang(pt-BR)", "/Lang(pt-BR)/OpenAction[3 0 R/Fit]")]
    [InlineData("/Lang(pt-BR)", "/Lang(pt-BR)/Extensions null")]
    [InlineData("/Pages 4 0 R", "/Pages 7 0 R")]
    public void Catalogo_SoMudaOFormulario(string de, string para) => DeveRecusarNaSegunda(de, para);

    [Fact(DisplayName = "O catálogo que passa a declarar permissões tem formato não reconhecido")]
    public void PermissoesNoCatalogo_SaoRecusadas() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("/Lang(pt-BR)", "/Lang(pt-BR)/Perms<</DocMDP 11 0 R>>")).DeveRecusarPelaForma(1);

    [Fact(DisplayName = "O catálogo continua sendo um dicionário")]
    public void CatalogoDeOutroTipo_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.NaRevisao(static revisao => revisao.ComObjeto(1, "null"))).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "Na página do carimbo, só a lista de anotações muda, e ela só ganha o campo, no fim")]
    [InlineData("/MediaBox[ 0 0 595.28 841.89]", "/MediaBox[0 0 595.28 842]")]
    [InlineData("/MediaBox[ 0 0 595.28 841.89]", "")]
    [InlineData("/MediaBox[ 0 0 595.28 841.89]", "/MediaBox[0 0 595.28 841.89]/Contents 7 0 R")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots null")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots[9 0 R 10 0 R]")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots[10 0 R 16 0 R]")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots[9 0 R 16 0 R 10 0 R]")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots[9 0 R 10 0 R 16 0 R 7 0 R]")]
    [InlineData("/Annots [9 0 R 10 0 R 16 0 R]", "/Annots[9 0 R 10 0 R 7 0 R]")]
    public void Pagina_SoGanhaOCampo(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.NaPagina(3))
        .ComAssinatura(assinatura => assinatura.NaPagina(3).Trocar(de, para)).DeveRecusarPelaAlteracao(2);

    [Theory(DisplayName = "A lista de anotações em objeto separado segue a mesma regra, e continua no objeto em que estava ou vai para um novo")]
    [InlineData("[7 0 R 10 0 R]", "[10 0 R]")]
    [InlineData("[7 0 R 10 0 R]", "[7 0 R]")]
    [InlineData("[7 0 R 10 0 R]", "<<>>")]
    public void AnotacoesSeparadas_SoGanhamOCampo(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura(assinatura => assinatura.NaPagina(2).Trocar(de, para)).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "A página não passa a usar como lista de anotações um objeto que já existia")]
    [InlineData("6 0 R", null, null)]
    [InlineData("7 0 R", 7, "[10 0 R]")]
    [InlineData("6 0 R", 6, "[10 0 R]")]
    public void AnotacoesEmObjetoQueJaExistia_SaoRecusadas(string lista, int? numero, string? valor) => new DocumentoAssinadoBuilder()
        .ComAssinatura(assinatura => assinatura.Trocar("/Annots [10 0 R]", $"/Annots {lista}").NaRevisao(revisao =>
            _ = numero is { } existente && valor is not null ? revisao.ComObjeto(existente, valor) : revisao)).DeveRecusarPelaAlteracao(1);

    [Fact(DisplayName = "O campo entra na página que ele indica, e não em outra")]
    public void CampoEmOutraPagina_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("/P @pagina", "/P 5 0 R")).DeveRecusarPelaAlteracao(1);

    [Theory(DisplayName = "Nenhum outro objeto existente é gravado de novo, nem com o mesmo valor, inclusive os da assinatura anterior")]
    [InlineData(2, "<</Title(Outro)>>")]
    [InlineData(4, "<</Type/Pages/Kids[3 0 R 5 0 R 8 0 R]/Count 3>>")]
    [InlineData(5, "<</Type/Page/Parent 4 0 R/MediaBox[0 0 595.28 841.89]/Annots 6 0 R>>")]
    [InlineData(6, "[7 0 R]")]
    [InlineData(7, "<</Type/Annot/Subtype/Link/Rect[1 2 3 4]>>")]
    [InlineData(9, "null")]
    [InlineData(10, "null")]
    [InlineData(11, "<</Type/Sig>>")]
    [InlineData(12, "<</Length 0>>stream\n\nendstream")]
    [InlineData(13, "<</Length 0>>stream\n\nendstream")]
    [InlineData(14, "<</BitsPerComponent 8/Predictor 15/Columns 440/Colors 3>>")]
    [InlineData(15, "null")]
    public void OutroObjetoExistente_NaoEGravadoDeNovo(int numero, string valor) => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(assinatura => assinatura.NaRevisao(revisao => revisao.ComObjeto(numero, valor))).DeveRecusarPelaAlteracao(2);

    [Fact(DisplayName = "O stream que guarda os objetos do PDF gerado não é gravado de novo")]
    public void StreamDeObjetosDoGerado_NaoEGravadoDeNovo() => DocumentoAssinadoBuilder.SobreOPdfDoSistema()
        .ComAssinatura(static assinatura => assinatura.NaRevisao(static revisao => revisao.ComObjeto(1080, "<</Length 1>>stream\n \nendstream")))
        .DeveRecusarPelaAlteracao(1);

    [Fact(DisplayName = "O stream de referências da revisão não ocupa o número de um objeto existente")]
    public void StreamDeReferenciasNoLugarDeOutroObjeto_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.NaRevisao(static revisao => revisao.ComNumeroDoStream(7).ComValor("Size", "15")))
        .DeveRecusarPelaAlteracao(1);

    [Fact(DisplayName = "O objeto novo que não faz parte da assinatura é recusado")]
    public void ObjetoNovoSemUso_ERecusado() => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(static assinatura => assinatura.ComObjeto("sobra", "null")).DeveRecusarPelaAlteracao(2);

    [Fact(DisplayName = "A revisão sem assinatura, entre duas com assinatura, é recusada")]
    public void RevisaoSemAssinatura_ERecusada()
    {
        Recusar(static _ => { });
        Recusar(static revisao => revisao.ComObjeto(revisao.PrimeiroNumeroNovo, "null"));
        Recusar(static revisao => revisao.ComObjeto(1, "<</Type/Catalog/Pages 4 0 R/Lang(pt-BR)/AcroForm<</Fields[10 0 R]/SigFlags 3>>>>"));

        static void Recusar(Action<RevisaoEscritaBuilder> objetos) => new DocumentoAssinadoBuilder()
            .ComAssinatura().ComOutraRevisao(objetos).ComAssinatura().DeveRecusarPelaAlteracao(2);
    }

    [Fact(DisplayName = "Duas assinaturas na mesma revisão são recusadas")]
    public void DuasAssinaturasNaMesmaRevisao_SaoRecusadas() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura
            .Trocar("/Fields [10 0 R]", "/Fields[@outro @campo]").Trocar("/Annots [10 0 R]", "/Annots[@outro @campo]")
            .ComObjeto("outro", "<</FT/Sig/Type/Annot/Subtype/Widget/F 132/T(Outra)/V @outraassinatura/P 3 0 R/Rect[10 80 175 125]/AP<</N @outrodesenho>>>>")
            .ComObjeto("outraassinatura", "<</Type/Sig/Filter/Adobe.PPKLite/SubFilter/adbe.pkcs7.detached/M(D:20261223)/Contents<3082>/ByteRange[0 1 2 3]>>")
            .ComObjeto("outrodesenho", "<</Length 1/Type/XObject/Subtype/Form/Resources<</XObject<</Im1 @outraimagem>>>>/FormType 1/BBox[0 0 165 45]>>stream\n \nendstream")
            .ComObjeto("outraimagem", "<</Length 1/Type/XObject/Subtype/Image/Filter/FlateDecode/BitsPerComponent 8/Width 1/Height 1/ColorSpace/DeviceRGB/DecodeParms<</BitsPerComponent 8/Predictor 15/Columns 1/Colors 3>>>>stream\n \nendstream"))
        .DeveRecusarPelaAlteracao(1);

    private static void DeveRecusarNaSegunda(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura().ComAssinatura(assinatura => assinatura.Trocar(de, para)).DeveRecusarPelaAlteracao(2);
}
