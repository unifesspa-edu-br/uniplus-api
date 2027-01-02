namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoDoOfficeBuilder;

public sealed class AutoriaNoExcelTests
{
    private const string Fernanda = PersonasDeTeste.NomeFernandaDrumond;
    private const string Ariel = PersonasDeTeste.NomeSocialFernandaDrumond;
    private const string Kevin = PersonasDeTeste.NomeKevinCarvalho;
    private const string Discussao = "tc={6F9619FF-8B86-D011-B42D-00CF4FC964FF}";

    private static readonly AutoriaNoOffice Office = new();
    private static readonly XNamespace S = EspacoDoExcel;

    [Fact(DisplayName = "O autor do comentário e o nome no começo do texto viram Autor, e o resto do texto fica")]
    public void Comentario_PerdeAutorEPrefixo()
    {
        PacoteLido depois = ComComentarios([Fernanda], $"<r><rPr><b/></rPr><t>{Fernanda}:</t></r><r><t xml:space=\"preserve\">\nConferir o valor</t></r>");

        depois.NaoDeveTer(Fernanda);
        depois.Xml("xl/comments1.xml").Descendants(S + "author").Single().Value.Should().Be("Autor");
        TextosDe(depois).Should().Equal("Autor:\nConferir o valor");
    }

    [Theory(DisplayName = "O nome do começo sai mesmo repartido entre trechos ou junto com o texto")]
    [InlineData("<r><t>Kevin Anderson</t></r><r><t> Carvalho: conferir</t></r>")]
    [InlineData("<r><t>Kevin</t></r><r><t> Anderson Carvalho</t></r><r><t>:</t></r><r><t> conferir</t></r>")]
    [InlineData("<t>Kevin Anderson Carvalho: conferir</t>")]
    public void PrefixoRepartido_TambemSai(string texto)
    {
        PacoteLido depois = ComComentarios([Fernanda, Kevin], texto);

        TextosDe(depois).Should().Equal("Autor: conferir");
    }

    [Theory(DisplayName = "O começo do texto que não é o nome de um autor registrado fica como está")]
    [InlineData("Atenção: conferir")]
    [InlineData("Conferir com Kevin: valor")]
    [InlineData("Kevin Anderson Carvalho conferiu")]
    [InlineData(": conferir")]
    public void OutroComeco_Fica(string texto)
    {
        PacoteLido depois = ComComentarios([Kevin, string.Empty], $"<t>{texto}</t>");

        TextosDe(depois).Should().Equal(texto);
    }

    [Fact(DisplayName = "Cada comentário é tratado com o próprio começo")]
    public void VariosComentarios_CadaUmComOSeuComeco()
    {
        PacoteLido depois = ComComentarios([Fernanda, Ariel], $"<t>{Ariel}:a</t>", "<t>sem nome</t>", string.Empty, $"<t>{Fernanda}:b</t>");

        TextosDe(depois).Should().Equal("Autor:a", "sem nome", string.Empty, "Autor:b");
    }

    [Fact(DisplayName = "No comentário em discussão sai a pessoa e fica a ligação com a conversa")]
    public void ComentarioEmDiscussao_PerdeAPessoaEFicaLigado()
    {
        const string Espaco = "http://schemas.microsoft.com/office/spreadsheetml/2018/threadedcomments";
        string pessoas = $$"""<personList xmlns="{{Espaco}}"><person displayName="{{Kevin}}" id="{A1}" userId="S::kevin@exemplo.test" providerId="AD"/></personList>""";
        string conversa = $$"""<ThreadedComments xmlns="{{Espaco}}"><threadedComment ref="A1" personId="{A1}"><text>Conferir</text></threadedComment></ThreadedComments>""";
        byte[] original = Xlsx().ComParteDoExcel("comments1", "comments", Comentarios([Discussao], "<t>[Comentário em discussão]</t>"))
            .Com("xl/persons/person.xml", pessoas, "application/xml").Com("xl/threadedComments/threadedComment1.xml", conversa, "application/xml").Montar();

        PacoteLido depois = PacoteLido.SemAutoria(Office, original);

        depois.NaoDeveTer(Kevin, "kevin@exemplo.test", "\"AD\"");
        depois.Texto("xl/persons/person.xml").Should().Contain("displayName=\"Autor\" id=\"{A1}\" userId=\"Autor\" providerId=\"None\"");
        depois.Texto("xl/comments1.xml").Should().Contain(Discussao);
        depois.Texto("xl/threadedComments/threadedComment1.xml").Should().Be(conversa);
    }

    [Theory(DisplayName = "Quem reservou, alterou ou atualizou a pasta de trabalho sai dos atributos")]
    [InlineData("revisionHeaders", "header guid=\"{A}\" userName", "userName=\"Autor\"")]
    [InlineData("revisionLog", "rcmt sheetId=\"1\" author", "author=\"Autor\"")]
    [InlineData("users", "userInfo guid=\"{A}\" name", "name=\"Autor\"")]
    [InlineData("workbookDaPasta", "fileSharing readOnlyRecommended=\"1\" userName", "<fileSharing readOnlyRecommended=\"1\" />")]
    public void AtributoComNome_Sai(string raiz, string elemento, string esperado)
    {
        PacoteLido depois = PacoteLido.SemAutoria(Office, Xlsx().ComParteDoExcel("outra", raiz, $"<{elemento}=\"{Fernanda}\"/>").Montar());

        depois.NaoDeveTer(Fernanda);
        depois.Texto("xl/outra.xml").Should().Contain(esperado);
    }

    [Theory(DisplayName = "Quem atualizou a tabela dinâmica sai, no formato usual e no estrito")]
    [InlineData(EspacoDoExcel)]
    [InlineData("http://purl.oclc.org/ooxml/spreadsheetml/main")]
    public void TabelaDinamica_PerdeQuemAtualizou(string espaco)
    {
        string tabela = $"""<x:pivotCacheDefinition xmlns:x="{espaco}" refreshedBy="{Kevin}" recordCount="3"/>""";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Xlsx().Com("xl/pivotCache/pivotCacheDefinition1.xml", tabela, "application/xml").Montar());

        depois.NaoDeveTer(Kevin, "refreshedBy");
        depois.Texto("xl/pivotCache/pivotCacheDefinition1.xml").Should().Contain("recordCount=\"3\"");
    }

    [Fact(DisplayName = "A pasta em que a planilha estava sai")]
    public void PastaDoArquivo_Sai()
    {
        string pasta = $"""
            <mc:AlternateContent xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"><mc:Choice Requires="x15"><x15ac:absPath url="C:\Users\{Kevin}\" xmlns:x15ac="http://schemas.microsoft.com/office/spreadsheetml/2010/11/ac"/></mc:Choice></mc:AlternateContent><sheets/>
            """;

        PacoteLido depois = PacoteLido.SemAutoria(Office, Xlsx(pasta).Montar());

        depois.NaoDeveTer(Kevin, "absPath");
        depois.Texto("xl/workbook.xml").Should().Contain("<sheets />");
    }

    [Fact(DisplayName = "O cenário fica, sem quem o criou e sem o comentário que traz o nome")]
    public void Cenario_PerdeUsuarioEComentario()
    {
        string cenarios = $"""<sheetData/><scenarios current="0"><scenario name="Maior renda" count="1" user="{Kevin}" comment="Criado por {Kevin} em 1/12/2026"><inputCells r="B1" val="20"/></scenario></scenarios>""";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Xlsx().ComParteDoExcel("planilha1", "worksheet", cenarios).Montar());

        depois.Texto("xl/planilha1.xml").Should().EndWith(
            """<sheetData /><scenarios current="0"><scenario name="Maior renda" count="1"><inputCells r="B1" val="20" /></scenario></scenarios></worksheet>""");
    }

    [Theory(DisplayName = "As exibições pessoais saem inteiras, e o resto da parte fica igual")]
    [InlineData("workbook", "customWorkbookViews", "customWorkbookView")]
    [InlineData("worksheet", "customSheetViews", "customSheetView")]
    public void ExibicoesPessoais_SaemInteiras(string raiz, string bloco, string exibicao)
    {
        string conteudo = $"<a b=\"1\" /><{bloco}><{exibicao} name=\"{Kevin} - Exibição pessoal\" guid=\"1\"><pageMargins left=\"1\"/></{exibicao}></{bloco}><c>2</c>";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Xlsx().ComParteDoExcel("outra", raiz, conteudo).Montar());

        depois.Texto("xl/outra.xml").Should().EndWith($"\"><a b=\"1\" /><c>2</c></{raiz}>");
    }

    private static PacoteLido ComComentarios(string[] autores, params string[] textos) =>
        PacoteLido.SemAutoria(Office, Xlsx().ComParteDoExcel("comments1", "comments", Comentarios(autores, textos)).Montar());

    private static string Comentarios(string[] autores, params string[] textos) =>
        $"<authors>{string.Concat(autores.Select(static autor => $"<author>{autor}</author>"))}</authors>"
        + $"<commentList>{string.Concat(textos.Select(static texto => $"<comment ref=\"A1\" authorId=\"0\"><text>{texto}</text></comment>"))}</commentList>";

    private static IEnumerable<string> TextosDe(PacoteLido pacote) =>
        pacote.Xml("xl/comments1.xml").Descendants(S + "comment").Select(static comentario => comentario.Value);
}
