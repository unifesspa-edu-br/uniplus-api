namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Verificador.UnitTests.Cenarios.DocumentoDoOfficeBuilder;

public sealed class AutoriaNoWordTests
{
    private const string Fernanda = PersonasDeTeste.NomeFernandaDrumond;
    private const string Kevin = PersonasDeTeste.NomeKevinCarvalho;
    private const string Data = "w:date=\"2026-12-01T10:00:00Z\"";

    private static readonly AutoriaNoOffice Office = new();
    private static readonly XNamespace W = EspacoDoWord;

    [Fact(DisplayName = "As alterações registradas ficam, com o texto e a data, sem o nome de quem as fez")]
    public void AlteracoesRegistradas_PerdemSoONome()
    {
        string corpo = $"""<w:p><w:ins w:id="1" w:author="{Fernanda}" {Data}><w:r><w:t>incluído</w:t></w:r></w:ins><w:del w:id="2" w:author="{Kevin}" {Data}><w:r><w:delText>excluído</w:delText></w:r></w:del><w:pPr><w:pPrChange w:id="3" w:author="{Kevin}"/></w:pPr></w:p>""";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Docx(corpo).Montar());

        depois.NaoDeveTer(Fernanda, Kevin);
        depois.Xml("word/document.xml").Descendants().Attributes(W + "author").Select(static autor => autor.Value).Should().Equal("Autor", "Autor", "Autor");
        depois.Texto("word/document.xml").Should().Contain("incluído").And.Contain("excluído").And.Contain(Data);
    }

    [Theory(DisplayName = "A busca alcança cabeçalho, rodapé, notas e comentários")]
    [InlineData("header1", "hdr")]
    [InlineData("footer1", "ftr")]
    [InlineData("footnotes", "footnotes")]
    [InlineData("endnotes", "endnotes")]
    [InlineData("comments", "comments")]
    [InlineData("glossary/document", "glossaryDocument")]
    public void OutrasPartesDoTexto_TambemPerdemONome(string parte, string raiz)
    {
        string conteudo = $"""<w:comment w:id="0" w:author="{Fernanda}" w:initials="FLND" {Data}><w:p><w:r><w:t>Texto que fica</w:t></w:r></w:p></w:comment>""";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Docx().ComParteDoWord(parte, raiz, conteudo).Montar());

        depois.NaoDeveTer(Fernanda, "FLND", "initials");
        depois.Texto($"word/{parte}.xml").Should().Contain("w:author=\"Autor\"").And.Contain("Texto que fica");
    }

    [Theory(DisplayName = "O nome é achado pelo espaço de nomes, com qualquer prefixo e no formato estrito")]
    [InlineData(EspacoDoWord)]
    [InlineData("http://purl.oclc.org/ooxml/wordprocessingml/main")]
    public void OutroPrefixoEFormatoEstrito_TambemPerdemONome(string espaco)
    {
        string comentarios = $"""<z:comments xmlns:z="{espaco}"><z:comment z:id="0" z:author="{Fernanda}" z:initials="FLND"/></z:comments>""";

        PacoteLido depois = PacoteLido.SemAutoria(
            Office, Docx().Com("word/comments.xml", comentarios, "application/xml", $"{Relacoes}/comments").Montar());

        depois.NaoDeveTer(Fernanda, "FLND");
        depois.Texto("word/comments.xml").Should().Contain("z:author=\"Autor\"");
    }

    [Fact(DisplayName = "A lista de pessoas sai com a relação e o tipo declarado")]
    public void ListaDePessoas_SaiInteira()
    {
        string pessoas = $"""<w15:people xmlns:w15="http://schemas.microsoft.com/office/word/2012/wordml"><w15:person w15:author="{Kevin}"/></w15:people>""";

        PacoteLido depois = PacoteLido.SemAutoria(
            Office, Docx().Com("word/people.xml", pessoas, "application/xml", "http://schemas.microsoft.com/office/2011/relationships/people").Montar());

        depois.NaoDeveTer(Kevin, "people");
    }

    [Theory(DisplayName = "Nos comentários modernos sai a conta de quem reagiu ou recebeu uma tarefa")]
    [InlineData("http://schemas.microsoft.com/office/comments/2020/reactions")]
    [InlineData("http://schemas.microsoft.com/office/tasks/2019/documenttasks")]
    public void ComentariosModernos_PerdemAConta(string espaco)
    {
        string reacoes = $"""<r:reactions xmlns:r="{espaco}"><r:user userId="S::{Kevin}" userProvider="AD" userName="{Kevin}"/></r:reactions>""";

        PacoteLido depois = PacoteLido.SemAutoria(Office, Docx().Com("word/commentsExtensible.xml", reacoes, "application/xml").Montar());

        depois.NaoDeveTer(Kevin, "\"AD\"");
        depois.Texto("word/commentsExtensible.xml").Should().Contain("userId=\"Autor\" userProvider=\"None\" userName=\"Autor\"");
    }

    [Fact(DisplayName = "O modelo anexado sai das configurações e das relações, sem recusar o documento")]
    public void ModeloAnexado_SaiComARelacao()
    {
        string configuracoes = $"""<w:zoom w:percent="100"/><w:attachedTemplate xmlns:r="{Relacoes}" r:id="rId3"/>""";
        byte[] original = Docx().ComParteDoWord("settings", "settings", configuracoes)
            .ComRelacao($"{Relacoes}/attachedTemplate", $"file:///C:\\Users\\{Kevin}\\Normal.dotm", "External", "word/settings.xml").Montar();

        PacoteLido depois = PacoteLido.SemAutoria(Office, original);

        depois.NaoDeveTer(Kevin, "attachedTemplate");
        depois.Texto("word/settings.xml").Should().Contain("w:percent=\"100\"");
    }

    [Fact(DisplayName = "A permissão de edição fica, com o grupo, sem a conta de quem pode editar")]
    public void PermissaoDeEdicao_PerdeSoAConta()
    {
        PacoteLido depois = PacoteLido.SemAutoria(Office, Docx($"<w:permStart w:id=\"1\" w:edGrp=\"everyone\" w:ed=\"{Kevin}\"/><w:permEnd w:id=\"1\"/>").Montar());

        depois.NaoDeveTer(Kevin, "w:ed=");
        depois.Texto("word/document.xml").Should().Contain("<w:permStart w:id=\"1\" w:edGrp=\"everyone\" />").And.Contain("w:permEnd");
    }

    [Fact(DisplayName = "O autor já em branco fica como está")]
    public void AutorEmBranco_NaoMudaOArquivo()
    {
        byte[] original = Docx("<w:p><w:ins w:id=\"1\" w:author=\"\"/></w:p>").Montar();

        PacoteLido.SemAutoria(Office, original).Bytes("word/document.xml").Should().Equal(PacoteLido.De(original).Bytes("word/document.xml"));
    }
}
