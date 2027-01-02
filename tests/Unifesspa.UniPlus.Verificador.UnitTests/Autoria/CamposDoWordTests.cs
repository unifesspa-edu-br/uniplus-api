namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using System.Security;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoDoOfficeBuilder;

public sealed class CamposDoWordTests
{
    private const string Abre = "<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r>";
    private const string Separa = "<w:r><w:fldChar w:fldCharType=\"separate\"/></w:r>";
    private const string Fecha = "<w:r><w:fldChar w:fldCharType=\"end\"/></w:r>";

    private static readonly AutoriaNoOffice Office = new();

    [Theory(DisplayName = "Os campos comuns de um documento são aceitos e continuam iguais")]
    [InlineData("PAGE")]
    [InlineData(" PAGE   \\* MERGEFORMAT ")]
    [InlineData(" NUMPAGES ")]
    [InlineData(" TOC \\o \"1-3\" \\h \\z \\u ")]
    [InlineData(" DATE \\@ \"dd/MM/yyyy\" ")]
    [InlineData(" HYPERLINK \"https://www.unifesspa.edu.br/edital?a=1\" ")]
    [InlineData(" HYPERLINK \\l \"_Toc123\" ")]
    [InlineData(" TITLE ")]
    [InlineData(" DOCPROPERTY Title \\* MERGEFORMAT ")]
    [InlineData(" DOCPROPERTY  \"Pages\" ")]
    [InlineData(" INFO NumPages ")]
    [InlineData(" MERGEFIELD AUTHOR ")]
    [InlineData("FILENAME")]
    [InlineData(" INFO FileName ")]
    [InlineData(" TOC \\o \"1-3\" \\p \" \" ")]
    [InlineData(" PAGEREF _Toc1 \\p ")]
    [InlineData(" FILENAME \\* MERGEFORMAT ")]
    [InlineData(" FORMTEXT ")]
    [InlineData(" =SUM(ABOVE) ")]
    [InlineData(" DATE \\@ \"dd / MM / yyyy\" ")]
    [InlineData(" MERGEFIELD Cidade \\f \"/PA\" ")]
    [InlineData(" MERGEFIELD Cidade \\b \"/\" ")]
    [InlineData(" =1 \\# \"/0\" ")]
    [InlineData(" =10 / 2 ")]
    [InlineData(" =10 /2 ")]
    [InlineData(" HYPERLINK \"portal.exemplo.br\" ")]
    public void CampoComum_EAceito(string instrucao)
    {
        ArgumentNullException.ThrowIfNull(instrucao);

        foreach (byte[] original in new[] { ComCampoSimples(instrucao), ComCampoRepartido(instrucao) })
        {
            PacoteLido.SemAutoria(Office, original).Bytes("word/document.xml").Should().Equal(PacoteLido.De(original).Bytes("word/document.xml"));
        }
    }

    [Theory(DisplayName = "O campo que mostra um dado retirado recusa o documento, mesmo com a instrução repartida")]
    [InlineData("AUTHOR")]
    [InlineData(" author \\* Upper ")]
    [InlineData(" LASTSAVEDBY ")]
    [InlineData(" USERNAME ")]
    [InlineData(" KEYWORDS ")]
    [InlineData(" DOCPROPERTY Company ")]
    [InlineData(" DOCPROPERTY \"Manager\" \\* MERGEFORMAT ")]
    [InlineData(" DOCPROPERTY \"Title do projeto\" ")]
    [InlineData(" INFO Author ")]
    [InlineData(" FILENAME \\p \\* MERGEFORMAT ")]
    [InlineData(" filename \\* Upper \\P")]
    [InlineData("FILENAME\\p")]
    [InlineData(" INFO FileName \\p ")]
    [InlineData(" INFO \"FileName\" \\p ")]
    [InlineData(" DOCPROPERTY FileName \\p ")]
    public void CampoQueMostraAutoria_Recusa(string instrucao)
    {
        ArgumentNullException.ThrowIfNull(instrucao);

        Causa(ComCampoSimples(instrucao)).Should().Be(CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria);
        Causa(ComCampoRepartido(instrucao)).Should().Be(CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria);
    }

    [Theory(DisplayName = "O campo que lê outro arquivo recusa o documento")]
    [InlineData(" HYPERLINK \"file:///C:\\\\Users\\\\pasta\\\\a.docx\" ")]
    [InlineData(" INCLUDETEXT \"C:\\\\Users\\\\pasta\\\\a.docx\" ")]
    [InlineData(" LINK Excel.Sheet.12 \"\\\\\\\\servidor\\\\pasta\\\\a.xlsx\" ")]
    [InlineData(" INCLUDEPICTURE \"../pasta/foto.png\" ")]
    [InlineData(" INCLUDEPICTURE \"/Users/pasta/foto.png\" ")]
    [InlineData(" INCLUDEPICTURE \"./pasta/foto.png\" ")]
    [InlineData(" INCLUDETEXT \"//servidor/pasta/a.docx\" ")]
    [InlineData(" INCLUDEPICTURE /home/pasta/foto.png ")]
    [InlineData(" INCLUDEPICTURE ./pasta/foto.png \\d ")]
    public void CampoQueLeOutroArquivo_Recusa(string instrucao)
    {
        ArgumentNullException.ThrowIfNull(instrucao);

        Causa(ComCampoSimples(instrucao)).Should().Be(CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo);
        Causa(ComCampoRepartido(instrucao)).Should().Be(CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo);
    }

    [Theory(DisplayName = "O resultado que ainda traz o campo com o caminho de um arquivo não passa na conferência")]
    [InlineData(" INCLUDEPICTURE \"/Users/pasta/foto.png\" ")]
    [InlineData(" INCLUDEPICTURE \"./pasta/foto.png\" ")]
    [InlineData(" INCLUDETEXT \"//servidor/pasta/a.docx\" ")]
    [InlineData(" INCLUDEPICTURE /home/pasta/foto.png ")]
    [InlineData(" INCLUDEPICTURE ./pasta/foto.png ")]
    public void ResultadoComCaminho_NaoEConferido(string instrucao)
    {
        byte[] original = Docx("<w:p/>").Montar();

        Office.Conferir(new MemoryStream(original), new MemoryStream(ComCampoSimples(instrucao)), CancellationToken.None)
            .Should().Be(CausaDaAutoriaNaoRetirada.VinculoComOutroArquivo);
    }

    [Fact(DisplayName = "O campo de autor dentro de outro campo também recusa o documento")]
    public void CampoDentroDeOutro_Recusa()
    {
        string corpo = $"<w:p>{Abre}{Instrucao(" IF ")}{Abre}{Instrucao(" AUTHOR ")}{Fecha}{Instrucao(" = \"x\" \"a\" \"b\" ")}{Separa}{Fecha}</w:p>";

        Causa(Docx(corpo).Montar()).Should().Be(CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria);
    }

    [Theory(DisplayName = "O controle de conteúdo ligado ao título é aceito; ao autor, à empresa e ao SharePoint, recusa")]
    [InlineData("{6C3C8BC8-F283-45AE-878A-BAB7291924A1}", "/ns1:coreProperties[1]/ns0:title[1]", "", null)]
    [InlineData("{11111111-F283-45AE-878A-BAB7291924A1}", "/dados[1]/autor[1]", "", null)]
    [InlineData("{6C3C8BC8-F283-45AE-878A-BAB7291924A1}", "/ns1:coreProperties[1]/ns0:creator[1]", "", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("{6668398D-A668-4E3E-A5EB-62B293D839F1}", "/ns0:Properties[1]/ns0:Company[1]", "", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    [InlineData("{22222222-F283-45AE-878A-BAB7291924A1}", "/a[1]", "xmlns:a='http://schemas.microsoft.com/office/2006/metadata/properties'", CausaDaAutoriaNaoRetirada.CampoQueMostraAutoria)]
    public void ControleLigado_RecusaSoOQueMostraAutoria(string dados, string caminho, string prefixos, CausaDaAutoriaNaoRetirada? esperada)
    {
        string corpo = $"""<w:sdt><w:sdtPr><w:dataBinding w:prefixMappings="{prefixos}" w:xpath="{caminho}" w:storeItemID="{dados}"/></w:sdtPr></w:sdt>""";

        Causa(Docx(corpo).Montar()).Should().Be(esperada);
    }

    private static CausaDaAutoriaNaoRetirada? Causa(byte[] original) => PacoteLido.Causa(Office, original);

    private static byte[] ComCampoSimples(string instrucao) =>
        Docx($"<w:p><w:fldSimple w:instr=\"{SecurityElement.Escape(instrucao)}\"><w:r><w:t>1</w:t></w:r></w:fldSimple></w:p>").Montar();

    private static byte[] ComCampoRepartido(string instrucao)
    {
        int meio = instrucao.Length / 2;
        return Docx($"<w:p>{Abre}{Instrucao(instrucao[..meio])}{Instrucao(instrucao[meio..])}{Separa}<w:r><w:t>1</w:t></w:r>{Fecha}</w:p>").Montar();
    }

    private static string Instrucao(string trecho) => $"<w:r><w:instrText xml:space=\"preserve\">{SecurityElement.Escape(trecho)}</w:instrText></w:r>";
}
