namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class DocumentoGeradoTests
{
    private const string ValoresMenosComuns =
        """
        /Nulo null/Com#20Espaco 1/N#23 /A#2F#42/Acento(Inscrição e lotação)/Octal(\343\200\237\000)/Escapes(\(a\)\\\n\t\b\f)
        /ParentesesDentro(a(b)c)/Utf16<FEFF00E700E3>/TextoVazio()/HexadecimalVazio<>/ComQuebraEmHexadecimal<0D0A>
        /Ponto 841.91998/SemInteiro .5/SemDecimal 4./Inteiro 7/ComZeros 1.0/Negativo -12.50/Grande 2147483648/Quinze 123456.789012345
        /Sim true/Nao false/ListaVazia[]/DicionarioVazio<<>>/Misturada[1 0 2 0 R 7 null/A(b)[true]<</B null>>]
        """;

    [Fact(DisplayName = "O catálogo e todas as páginas do PDF do sistema são iguais aos lidos do próprio arquivo")]
    public void PdfDoSistema_NaoPerdeNada()
    {
        byte[] pdf = File.ReadAllBytes("Fixtures/pdf-gerado.pdf");
        ObjetosDoArquivo arquivo = new(pdf);

        DocumentoGerado gerado = DocumentoGerado.Ler(pdf);

        gerado.Paginas.Should().Equal(6, 24, 26, 28, 30, 32);
        gerado.Paginas.Should().OnlyContain(pagina => arquivo.EstaEmStream(pagina));
        gerado.Objetos.Keys.Should().BeEquivalentTo([1, 5, .. gerado.Paginas]);
        gerado.Objetos.Should().OnlyContain(objeto => objeto.Value.Equals(arquivo.Ler(objeto.Key)));
        gerado.Estado.Should().Be(new EstadoDePartida(arquivo.Startxref, DadosDoTrailer.De(arquivo.Trailer)));
    }

    [Fact(DisplayName = "Quem recebe os objetos e as páginas do PDF gerado não consegue mudá-los")]
    public void ObjetosEPaginas_NaoMudamDepoisDaLeitura()
    {
        DocumentoGerado gerado = DocumentoGerado.Ler(new PdfGeradoBuilder().Build());

        gerado.Objetos.Should().BeOfType<ReadOnlyDictionary<int, ValorDoPdf>>();
        gerado.Paginas.Should().BeOfType<ReadOnlyCollection<int>>();
    }

    [Fact(DisplayName = "O catálogo e as páginas são iguais aos do arquivo quando todos estão em stream de objetos")]
    public void CatalogoEmStreamDeObjetos_NaoPerdeNada()
    {
        byte[] pdf = ComValoresMenosComuns().BuildComObjetosEmStream();
        ObjetosDoArquivo arquivo = new(pdf);

        DocumentoGerado gerado = DocumentoGerado.Ler(pdf);

        arquivo.EstaEmStream(1).Should().BeTrue();
        gerado.Paginas.Should().Equal(3, 5, 8);
        gerado.Objetos.Keys.Should().BeEquivalentTo([1, 3, 4, 5, 6, 8]);
        gerado.Objetos.Should().OnlyContain(objeto => objeto.Value.Equals(arquivo.Ler(objeto.Key)));
        gerado.Estado.Should().Be(new EstadoDePartida(arquivo.Startxref, DadosDoTrailer.De(arquivo.Trailer)));
    }

    [Theory(DisplayName = "Os valores menos comuns são preservados no catálogo e na página, com qualquer tabela de referências")]
    [InlineData(true)]
    [InlineData(false)]
    public void ValoresMenosComuns_SaoPreservados(bool emStream)
    {
        PdfGeradoBuilder pdf = ComValoresMenosComuns();

        DocumentoGerado gerado = DocumentoGerado.Ler(emStream ? pdf.BuildComObjetosEmStream() : pdf.Build());

        gerado.Objetos[1].Should().Be(Ler($"<</Type/Catalog/Pages 4 0 R{ValoresMenosComuns}>>"));
        gerado.Objetos[3].Should().Be(Ler($"<</Type/Page/Parent 4 0 R{ValoresMenosComuns}>>"));
    }

    [Fact(DisplayName = "O texto entre parênteses preserva os bytes, exceto o retorno de carro")]
    public void BytesDoTexto_SaoPreservados()
    {
        byte[] bytes = [.. Enumerable.Range(0, 256).Where(static valor => valor != '\r').Select(static valor => (byte)valor)];
        string escrito = string.Concat(bytes.Select(static valor => $"\\{Convert.ToString(valor, 8).PadLeft(3, '0')}"));

        DocumentoGerado gerado = DocumentoGerado.Ler(ComNoCatalogo($"/Todos({escrito})").Build());

        gerado.Objetos[1].Should().BeOfType<ValorDoPdf.Dicionario>()
            .Which.Obrigatorio<ValorDoPdf.Texto>("Todos").Bytes.ToArray().Should().Equal(bytes);
    }

    [Fact(DisplayName = "O estado de partida traz a posição da tabela e o que o fim do PDF declara")]
    public void EstadoDePartida_EEntregue()
    {
        byte[] pdf = new PdfGeradoBuilder().Build();

        DocumentoGerado.Ler(pdf).Estado.Should().Be(new EstadoDePartida(
            Encoding.Latin1.GetString(pdf).IndexOf("xref", StringComparison.Ordinal),
            new DadosDoTrailer(10, new(1, 0), new(2, 0), new ValorDoPdf.Texto(new byte[] { 0xA1, 0xB2 }))));
        DocumentoGerado.Ler(new PdfGeradoBuilder().ComFinal("/Root 1 0 R/ID[<A1B2><A1B2>]").Build()).Estado.Trailer.Info.Should().BeNull();
    }

    [Theory(DisplayName = "O PDF gerado sem identificador com dois textos é defeito da geração, e a leitura falha")]
    [InlineData("")]
    [InlineData("/ID[]")]
    [InlineData("/ID[<A1B2>]")]
    [InlineData("/ID[<A1B2><A1B2><A1B2>]")]
    [InlineData("/ID[1 2]")]
    public void SemIdentificador_Lanca(string id) => DeveFalhar(new PdfGeradoBuilder().ComFinal($"/Root 1 0 R{id}"));

    [Theory(DisplayName = "O PDF gerado que já tem formulário é defeito da geração, e a leitura falha")]
    [InlineData("<</Fields[]>>")]
    [InlineData("7 0 R")]
    [InlineData("null")]
    public void ComFormulario_Lanca(string formulario) => DeveFalhar(ComNoCatalogo($"/AcroForm {formulario}"));

    [Theory(DisplayName = "O que não pode ser convertido sem perda não é lido")]
    [InlineData("/N#C3#A9 1")]
    [InlineData("/N#E9 1")]
    [InlineData("/A/N#E9")]
    [InlineData("/A(a\rb)")]
    [InlineData(@"/A(a\rb)")]
    [InlineData("/A 1 2")]
    [InlineData("/A 5 0 X")]
    public void ValorQuePerderiaAlgo_Lanca(string valor) => DeveFalhar(ComNoCatalogo(valor));

    [Theory(DisplayName = "A árvore de páginas que não tem a forma prevista não é lida")]
    [InlineData("<</Type/Pages/Kids[3 0 R 3 0 R]/Count 2>>")]
    [InlineData("<</Type/Pages/Kids[4 0 R]/Count 1>>")]
    [InlineData("<</Type/Pages/Count 1>>")]
    [InlineData("[3 0 R]")]
    public void PaginasForaDaForma_Lanca(string paginas) => DeveFalhar(new PdfGeradoBuilder().ComObjeto(4, paginas));

    [Theory(DisplayName = "O fim do PDF gerado aponta para a tabela de referências")]
    [InlineData("startxref\n1")]
    [InlineData("outra\n")]
    public void FimQueNaoApontaParaATabela_Lanca(string fim)
    {
        byte[] pdf = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(new PdfGeradoBuilder().Build())
            .Replace("startxref\n", fim, StringComparison.Ordinal));

        FluentActions.Invoking(() => DocumentoGerado.Ler(pdf)).Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "Duas páginas não têm a mesma lista de anotações, porque o campo entraria nas duas")]
    public void AnotacoesDeDuasPaginas_Lanca() =>
        DeveFalhar(new PdfGeradoBuilder().ComObjeto(3, "<</Type/Page/Parent 4 0 R/MediaBox[0 0 1 1]/Annots 6 0 R>>"));

    [Fact(DisplayName = "A falha informa só o tipo dela, sem trecho do documento")]
    public void Falha_NaoRepeteODocumento()
    {
        InvalidOperationException falha = FluentActions.Invoking(static () => DocumentoGerado.Ler("nome da pessoa"u8.ToArray()))
            .Should().Throw<InvalidOperationException>().Which;

        falha.ToString().Should().Contain("Exception)").And.NotContain("pessoa");
        falha.InnerException.Should().BeNull();
    }

    private static void DeveFalhar(PdfGeradoBuilder pdf) =>
        FluentActions.Invoking(() => DocumentoGerado.Ler(pdf.Build())).Should().Throw<InvalidOperationException>();

    private static PdfGeradoBuilder ComNoCatalogo(string valores) =>
        new PdfGeradoBuilder().ComObjeto(1, string.Create(CultureInfo.InvariantCulture, $"<</Type/Catalog/Pages 4 0 R{valores}>>"));

    private static PdfGeradoBuilder ComValoresMenosComuns() =>
        ComNoCatalogo(ValoresMenosComuns).ComObjeto(3, $"<</Type/Page/Parent 4 0 R{ValoresMenosComuns}>>");

    private static ValorDoPdf.Dicionario Ler(string escrito) =>
        (ValorDoPdf.Dicionario)new LeitorDeValoresDoPdf(Encoding.Latin1.GetBytes(escrito), 0).LerValor();
}
