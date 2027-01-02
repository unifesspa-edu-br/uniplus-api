namespace Unifesspa.UniPlus.Verificador.UnitTests.Autoria;

using System.Buffers.Binary;

using AwesomeAssertions;

using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Autoria;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class PacoteDoDocumentoTests
{
    private const int UmMegabyte = 1024 * 1024;

    private static readonly AutoriaNoOffice Office = new();
    private static readonly AutoriaNoOpenDocument OpenDocument = new();

    [Theory(DisplayName = "O nome de parte que sai da pasta do pacote é recusado")]
    [InlineData("../fora.xml")]
    [InlineData("word/../../fora.xml")]
    [InlineData("/etc/fora.xml")]
    [InlineData("C:/fora.xml")]
    [InlineData("word\\fora.xml")]
    public void NomeInseguro_Recusa(string nome)
    {
        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Com(nome, "<a/>").Montar()).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);
        PacoteLido.Causa(OpenDocument, DocumentoOpenDocumentBuilder.Odt().Com(nome, "<a/>").Montar()).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);
    }

    [Theory(DisplayName = "O nome repetido é recusado; no Office, também quando só a caixa muda")]
    [InlineData("a/parte.bin", "a/parte.bin", CausaDaAutoriaNaoRetirada.EstruturaInvalida, CausaDaAutoriaNaoRetirada.EstruturaInvalida)]
    [InlineData("a/parte.bin", "A/Parte.bin", CausaDaAutoriaNaoRetirada.EstruturaInvalida, null)]
    public void NomeRepetido_Recusa(string um, string outro, CausaDaAutoriaNaoRetirada noOffice, CausaDaAutoriaNaoRetirada? noOpenDocument)
    {
        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Com(um, "a").Com(outro, "b").Montar()).Should().Be(noOffice);
        PacoteLido.Causa(OpenDocument, DocumentoOpenDocumentBuilder.Odt().Com(um, "a").Com(outro, "b").Montar()).Should().Be(noOpenDocument);
    }

    [Fact(DisplayName = "O pacote que expande além de 100 MB no total é recusado")]
    public void ExpansaoAlemDoLimite_Recusa()
    {
        string metade = new('a', 50 * UmMegabyte);

        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Com("a.bin", metade).Com("b.bin", metade).Montar())
            .Should().Be(CausaDaAutoriaNaoRetirada.LimiteExcedido);
    }

    [Theory(DisplayName = "O XML acima de 8 MB é recusado, com ou sem autoria")]
    [InlineData("Autor", 7, null)]
    [InlineData(PersonasDeTeste.NomeKevinCarvalho, 7, null)]
    [InlineData("Autor", 8, CausaDaAutoriaNaoRetirada.LimiteExcedido)]
    [InlineData(PersonasDeTeste.NomeKevinCarvalho, 8, CausaDaAutoriaNaoRetirada.LimiteExcedido)]
    public void XmlGrande_Recusa(string autor, int megabytesDeTexto, CausaDaAutoriaNaoRetirada? esperada)
    {
        string corpo = $"<w:p><w:ins w:author=\"{autor}\"><w:r><w:t>{new string('a', megabytesDeTexto * UmMegabyte)}</w:t></w:r></w:ins></w:p>";

        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx(corpo).Montar()).Should().Be(esperada);
    }

    [Fact(DisplayName = "A imagem maior que o limite do XML é aceita")]
    public void ImagemGrande_EAceita()
    {
        string imagem = new('a', 20 * UmMegabyte);

        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Com("word/media/a.png", imagem).Montar()).Should().BeNull();
        PacoteLido.Causa(OpenDocument, DocumentoOpenDocumentBuilder.Odt().Com("Pictures/a.png", imagem).Montar()).Should().BeNull();
    }

    [Theory(DisplayName = "No Office, dois nomes que levam à mesma parte são recusados")]
    [InlineData("docProps/./thumbnail.jpeg")]
    [InlineData("docProps/thumb%6Eail.jpeg")]
    public void NomesEquivalentes_Recusa(string outro) =>
        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Com("docProps/thumbnail.jpeg", "a").Com(outro, "b").Montar())
            .Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);

    [Theory(DisplayName = "O pacote aceita até 5.000 partes")]
    [InlineData(5_000, null)]
    [InlineData(5_001, CausaDaAutoriaNaoRetirada.LimiteExcedido)]
    public void QuantidadeDePartes_TemLimite(int quantidade, CausaDaAutoriaNaoRetirada? esperada)
    {
        // O documento montado já tem o tipo de mídia, o conteúdo e o manifesto.
        DocumentoOpenDocumentBuilder documento = DocumentoOpenDocumentBuilder.Odt();
        foreach (int numero in Enumerable.Range(0, quantidade - 3))
        {
            documento.Com($"Pictures/{numero}.png", "a");
        }

        PacoteLido.Causa(OpenDocument, documento.Montar()).Should().Be(esperada);
    }

    [Fact(DisplayName = "O tamanho declarado menor que o real não deixa o conteúdo sair cortado")]
    public void TamanhoDeclaradoMenor_Recusa()
    {
        byte[] original = DocumentoDoOfficeBuilder.Docx().Com("word/media/a.bin", new string('a', 5_000)).Montar();
        int entrada = original.AsSpan().LastIndexOf("PK\u0001\u0002"u8);
        BinaryPrimitives.WriteInt32LittleEndian(original.AsSpan(entrada + 24), 10);

        PacoteLido.Causa(Office, original).Should().NotBeNull();
    }

    [Fact(DisplayName = "A parte cifrada é recusada como protegida")]
    public void ParteCifrada_Recusa()
    {
        byte[] original = DocumentoDoOfficeBuilder.Docx().Montar();
        int entrada = original.AsSpan().LastIndexOf("PK\u0001\u0002"u8);
        original[entrada + 8] |= 1;

        PacoteLido.Causa(Office, original).Should().Be(CausaDaAutoriaNaoRetirada.Protegido);
    }

    [Theory(DisplayName = "O que não é um pacote inteiro é recusado como ilegível")]
    [InlineData(0)]
    [InlineData(40)]
    [InlineData(400)]
    public void PacoteCortado_Recusa(int bytes) =>
        PacoteLido.Causa(Office, DocumentoDoOfficeBuilder.Docx().Montar()[..bytes]).Should().Be(CausaDaAutoriaNaoRetirada.EstruturaInvalida);
}
