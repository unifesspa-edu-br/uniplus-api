namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>
/// As chaves e os valores do campo, da assinatura e do carimbo. Salvo indicação, a mudança é na segunda assinatura: os objetos
/// 10 a 15 são da primeira.
/// </summary>
public sealed class AssinaturaNoPdfTests
{
    private const string Trecho = $"/ByteRange[0 {AssinaturaEscrita.LugarDoTrecho}]";
    private const string BlocoDaSegunda = "/Contents<3082000200000000000000000000000000000000000000000000000000000000>";
    private const string Restricao =
        "/Reference[<</Type/SigRef/TransformMethod/DocMDP/TransformParams<</Type/TransformParams/P 2/V/1.2>>>>]";

    [Theory(DisplayName = "O campo tem exatamente as chaves previstas, com os valores previstos")]
    [InlineData("/FT/Sig", "")]
    [InlineData("/FT/Sig", "/FT/Tx")]
    [InlineData("/Type/Annot", "")]
    [InlineData("/Type/Annot", "/Type/Sig")]
    [InlineData("/Subtype/Widget", "")]
    [InlineData("/Subtype/Widget", "/Subtype/Link")]
    [InlineData("/F 132", "")]
    [InlineData("/F 132", "/F 4")]
    [InlineData("/T(Assinatura 2)", "")]
    [InlineData("/T(Assinatura 2)", "/T()")]
    [InlineData("/T(Assinatura 2)", "/T/Nome")]
    [InlineData("/T(Assinatura 2)", "/T(Assinatura 1)")]
    [InlineData("/T(Assinatura 2)", "/T<417373696E61747572612031>")]
    [InlineData("/V @assinatura", "")]
    [InlineData("/V @assinatura", "/V 11 0 R")]
    [InlineData("/V @assinatura", "/V @desenho")]
    [InlineData("/P @pagina", "")]
    [InlineData("/P @pagina", "/P 1 0 R")]
    [InlineData("/P @pagina", "/P 4 0 R")]
    [InlineData("/P @pagina", "/P 3 1 R")]
    [InlineData("/P @pagina", "/P 3")]
    [InlineData("/Rect[10 20.5 175 65.5]", "")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[10 20.5 10 65.5]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[175 20.5 10 65.5]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[10 65.5 175 65.5]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[1 0 1.00000000000000001 1]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[10.000000000000001 0 10.0000000000000010 1]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[0 10.000000000000001 1 10.0000000000000010]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[0 1 1 1.00000000000000001]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[10 20.5 175]")]
    [InlineData("/Rect[10 20.5 175 65.5]", "/Rect[10 20.5 175 65.5 1]")]
    [InlineData("/AP<</N @desenho>>", "")]
    [InlineData("/AP<</N @desenho>>", "/AP<<>>")]
    [InlineData("/AP<</N @desenho>>", "/AP<</D @desenho>>")]
    [InlineData("/AP<</N @desenho>>", "/AP<</N @desenho/D @desenho>>")]
    [InlineData("/AP<</N @desenho>>", "/AP<</N 12 0 R>>")]
    [InlineData("/AP<</N @desenho>>", "/AP<</N<</Sim @desenho>>>>")]
    [InlineData("/F 132", "/F 132/MK<<>>")]
    [InlineData("/F 132", "/F 132/A<<>>")]
    [InlineData("/F 132", "/F 132/Kids null")]
    public void Campo_SoTemOPrevisto(string de, string para) => DeveRecusarNaSegunda(de, para);

    [Fact(DisplayName = "O retângulo do campo tem quatro números")]
    public void RetanguloSemNumero_ERecusado() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("/Rect[10 ", "/Rect[(a) "))
        .DeveRecusarPelaForma(1, nameof(InvalidCastException));

    [Theory(DisplayName = "A assinatura tem exatamente as chaves previstas, com os valores previstos")]
    [InlineData("/Type/Sig", "")]
    [InlineData("/Type/Sig", "/Type/DocTimeStamp")]
    [InlineData("/Filter/Adobe.PPKLite", "")]
    [InlineData("/Filter/Adobe.PPKLite", "/Filter/Adobe.PPKMS")]
    [InlineData("/SubFilter/adbe.pkcs7.detached", "")]
    [InlineData("/SubFilter/adbe.pkcs7.detached", "/SubFilter/adbe.pkcs7.sha1")]
    [InlineData("/SubFilter/adbe.pkcs7.detached", "/SubFilter/ETSI.RFC3161")]
    [InlineData("/M(D:20261223)", "")]
    [InlineData("/M(D:20261223)", "/M 1")]
    [InlineData(BlocoDaSegunda, "")]
    [InlineData(BlocoDaSegunda, "/Contents(0)")]
    [InlineData(BlocoDaSegunda, "/Contents 0")]
    [InlineData(Trecho, "")]
    [InlineData(Trecho, "/ByteRange[0 1 2]")]
    [InlineData(Trecho, "/ByteRange[0 1 2 3 4]")]
    [InlineData(Trecho, "/ByteRange[0 1 2 3.0]")]
    [InlineData(Trecho, "/ByteRange[0 1 2 -3]")]
    [InlineData("/M(", "/Name(Pessoa)/M(")]
    [InlineData("/M(", "/Prop_Build<<>>/M(")]
    [InlineData("/M(", Restricao + "/M(")]
    public void Assinatura_SoTemOPrevisto(string de, string para) => DeveRecusarNaSegunda(de, para);

    [Fact(DisplayName = "As duas formas de assinatura avançada são aceitas")]
    public void OutraFormaDeAssinatura_EAceita() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("adbe.pkcs7.detached", "ETSI.CAdES.detached")).ComAssinatura().DeveAceitar(2);

    [Theory(DisplayName = "A restrição da primeira assinatura só admite novas assinaturas, e é a única")]
    [InlineData("/P 2", "/P 1")]
    [InlineData("/P 2", "/P 3")]
    [InlineData("/P 2", "")]
    [InlineData("/V/1.2", "/V/1.3")]
    [InlineData("/V/1.2", "")]
    [InlineData("/Type/TransformParams", "")]
    [InlineData("/Type/SigRef", "")]
    [InlineData("/TransformMethod/DocMDP", "/TransformMethod/FieldMDP")]
    [InlineData("/TransformMethod/DocMDP", "/TransformMethod/DocMDP/Data 1 0 R")]
    [InlineData("/Reference[", "/Reference[<<>>")]
    [InlineData("/Reference[", "/Reference null/Outra[")]
    public void RestricaoDaPrimeira_SoTemOPrevisto(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura(assinatura => assinatura.ComRestricao().Trocar(de, para)).DeveRecusarPelaForma(1);

    [Theory(DisplayName = "O desenho do carimbo tem exatamente as chaves previstas e só usa uma imagem nova")]
    [InlineData("/Type/XObject/Subtype/Form", "/Subtype/Form")]
    [InlineData("/Type/XObject/Subtype/Form", "/Type/XObject")]
    [InlineData("/Type/XObject/Subtype/Form", "/Type/XObject/Subtype/PS")]
    [InlineData("/Type/XObject/Subtype/Form", "/Type/Outro/Subtype/Form")]
    [InlineData("/FormType 1", "")]
    [InlineData("/FormType 1", "/FormType 2")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[0.0 0.0 0.0 45.0]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[0.0 0.0 165.0 0.0]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[1 0 1.00000000000000001 1]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[10.000000000000001 0 10.0000000000000010 1]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[0 10.000000000000001 1 10.0000000000000010]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[0 1 1 1.00000000000000001]")]
    [InlineData("/BBox[0.0 0.0 165.0 45.0]", "/BBox[0.0 0.0 165.0]")]
    [InlineData("/Resources<</XObject<</Im1 @imagem>>>>", "")]
    [InlineData("/Resources<</XObject<</Im1 @imagem>>>>", "/Resources<<>>")]
    [InlineData("/Resources<</XObject<</Im1 @imagem>>>>", "/Resources<</XObject<</Im1 @imagem>>/Font<<>>>>")]
    [InlineData("/Im1 @imagem", "")]
    [InlineData("/Im1 @imagem", "/Im1 @imagem/Im2 @imagem")]
    [InlineData("/Im1 @imagem", "/Im1 13 0 R")]
    [InlineData("/Im1 @imagem", "/Im1 7 0 R")]
    [InlineData("/Im1 @imagem", "/Im1 @parametros")]
    [InlineData("/FormType 1", "/FormType 1/Filter/FlateDecode")]
    [InlineData("/FormType 1", "/FormType 1/Matrix[1 0 0 1 0 0]")]
    [InlineData("/FormType 1", "/FormType 1/Group<<>>")]
    public void Desenho_SoTemOPrevisto(string de, string para) => DeveRecusarNaSegunda(de, para);

    [Fact(DisplayName = "O conteúdo do desenho é livre, porque fica preso à área do campo")]
    public void ConteudoDoDesenho_ELivre() => new DocumentoAssinadoBuilder()
        .ComAssinatura(static assinatura => assinatura.Trocar("/Im1 Do\n", "0 0 m S\n")).DeveAceitar(1);

    [Theory(DisplayName = "A imagem do carimbo tem exatamente as chaves previstas, com os valores previstos")]
    [InlineData("/Type/XObject/Subtype/Image", "/Subtype/Image")]
    [InlineData("/Type/XObject/Subtype/Image", "/Type/XObject")]
    [InlineData("/Type/XObject/Subtype/Image", "/Type/XObject/Subtype/Form")]
    [InlineData("/Filter/FlateDecode", "")]
    [InlineData("/Filter/FlateDecode", "/Filter/DCTDecode")]
    [InlineData("/BitsPerComponent 8/Width", "/Width")]
    [InlineData("/BitsPerComponent 8/Width", "/BitsPerComponent 4/Width")]
    [InlineData("/ColorSpace/DeviceRGB", "")]
    [InlineData("/ColorSpace/DeviceRGB", "/ColorSpace/DeviceGray")]
    [InlineData("/Width 440", "")]
    [InlineData("/Width 440", "/Width 0")]
    [InlineData("/Width 440", "/Width 440.5")]
    [InlineData("/Height 120", "")]
    [InlineData("/Height 120", "/Height 0")]
    [InlineData("/Height 120", "/Height/Nome")]
    [InlineData("/DecodeParms @parametros", "")]
    [InlineData("/DecodeParms @parametros", "/DecodeParms null")]
    [InlineData("/DecodeParms @parametros", "/DecodeParms 14 0 R")]
    [InlineData("<</BitsPerComponent 8/Predictor", "<</Predictor")]
    [InlineData("/Predictor 15", "")]
    [InlineData("/Predictor 15", "/Predictor/Nome")]
    [InlineData("/Columns 440", "")]
    [InlineData("/Columns 440", "/Columns 4.5")]
    [InlineData("/Colors 3", "")]
    [InlineData("/Colors 3", "/Colors(3)")]
    [InlineData("/Colors 3", "/Colors 3/EarlyChange 1")]
    [InlineData("/Height 120", "/Height 120/SMask 13 0 R")]
    [InlineData("/Height 120", "/Height 120/Interpolate true")]
    public void Imagem_SoTemOPrevisto(string de, string para) => DeveRecusarNaSegunda(de, para);

    [Theory(DisplayName = "Uma referência leva a um valor, e não a outra referência, e cada objeto novo tem um só papel")]
    [InlineData("/P @pagina", "/P @valor", " 3 0 R")]
    [InlineData("/T(Assinatura 2)", "/T @valor", "@campo")]
    [InlineData("/T(Assinatura 2)", "/T 21 1 R", "(Assinatura 2)")]
    [InlineData("/Width 440/Height 120", "/Width @valor/Height @valor", "120")]
    public void ReferenciaForaDoPrevisto_ERecusada(string de, string para, string valor) => DeveRecusarComOValorSeparado(de, para, valor);

    [Theory(DisplayName = "O tipo e o tamanho do desenho e da imagem não podem estar em objeto separado")]
    [InlineData("/Length 8", "/Length @valor", "8")]
    [InlineData("/Length 3", "/Length @valor", "3")]
    [InlineData("/Type/XObject/Subtype/Form", "/Type @valor/Subtype/Form", "/XObject")]
    [InlineData("/Type/XObject/Subtype/Image", "/Type @valor/Subtype/Image", "/XObject")]
    public void TipoOuTamanhoDoStreamSeparado_ERecusado(string de, string para, string valor) =>
        DeveRecusarComOValorSeparado(de, para, valor);

    [Fact(DisplayName = "O carimbo não usa um objeto da assinatura anterior, nem gravado de novo")]
    public void ObjetoDaAnteriorGravadoDeNovo_ERecusado() => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(static assinatura => assinatura.SemObjeto("parametros").Trocar("/DecodeParms @parametros", "/DecodeParms 14 0 R")
            .NaRevisao(static revisao => revisao.ComObjeto(14, "<</BitsPerComponent 8/Predictor 15/Columns 440/Colors 3>>")))
        .DeveRecusarPelaForma(2);

    private static void DeveRecusarComOValorSeparado(string de, string para, string valor) => new DocumentoAssinadoBuilder().ComAssinatura()
        .ComAssinatura(assinatura => assinatura.Trocar(de, para).ComObjeto("valor", valor)).DeveRecusarPelaForma(2);

    private static void DeveRecusarNaSegunda(string de, string para) => new DocumentoAssinadoBuilder()
        .ComAssinatura().ComAssinatura(assinatura => assinatura.Trocar(de, para)).DeveRecusarPelaForma(2);
}
