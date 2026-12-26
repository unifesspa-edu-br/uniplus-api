namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePlanilha;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static PlanilhaLida;

public sealed class GeradorDePlanilhaOdsTests
{
    private const string Titulo = "Anexo I – Classificação – Processo Seletivo Fictício";

    [Fact(DisplayName = "O tipo de mídia vem primeiro no arquivo, sem compressão, sem campo extra e sem marca de ordem dos bytes")]
    public void Gerar_PrimeiraEntrada_TipoDeMidiaSemCompressao()
    {
        byte[] ods = Gerar(Planilha(["1"]));

        ods[..4].Should().Equal(0x50, 0x4B, 0x03, 0x04);
        (Numero(ods, 6) & 0x08).Should().Be(0, "o tamanho vem antes do conteúdo, e não depois dele");
        (Numero(ods, 8), Numero(ods, 26), Numero(ods, 28)).Should().Be(((ushort)0, (ushort)8, (ushort)0));
        Encoding.ASCII.GetString(ods, 30, 8).Should().Be("mimetype");
        Encoding.ASCII.GetString(ods, 38, TiposDeMidiaDeArquivo.Ods.Length).Should().Be(TiposDeMidiaDeArquivo.Ods);
    }

    [Fact(DisplayName = "O pacote tem o índice e as partes que ele lista, todas em XML legível e sem marca de ordem dos bytes")]
    public void Gerar_Pacote_PartesLegiveisEListadas()
    {
        byte[] ods = Gerar(Planilha(["1"]));

        using ZipArchive pacote = Abrir(ods);
        pacote.Entries.Select(static entrada => entrada.FullName).Should()
            .Equal("mimetype", "META-INF/manifest.xml", "content.xml", "styles.xml", "meta.xml");
        foreach (ZipArchiveEntry entrada in pacote.Entries.Skip(1))
        {
            Bytes(entrada)[0].Should().Be((byte)'<', entrada.FullName);
            Parte(ods, entrada.FullName).Root.Should().NotBeNull(entrada.FullName);
        }

        Parte(ods, "META-INF/manifest.xml").Descendants(Manifest + "file-entry")
            .Select(static entrada => entrada.Attribute(Manifest + "full-path")!.Value).Should()
            .Equal("/", "content.xml", "styles.xml", "meta.xml");
    }

    [Fact(DisplayName = "O cabeçalho fica nas linhas de cabeçalho da aba, e as linhas de dados depois dele, na ordem dada")]
    public void Gerar_Aba_CabecalhoMarcadoELinhasEmOrdem()
    {
        XElement aba = Aba(Gerar(Planilha(["2", "Física"], ["1", "Química"])));

        aba.Attribute(Table + "name")!.Value.Should().Be("Anexo I");
        aba.Elements(Table + "table-column").Should().HaveCount(2);
        aba.Element(Table + "table-header-rows")!.Elements(Table + "table-row").Select(Celulas).Should().ContainSingle()
            .Which.Should().Equal("Posição", "Curso");
        aba.Elements(Table + "table-row").Select(Celulas).Should()
            .BeEquivalentTo(new[] { new[] { "2", "Física" }, ["1", "Química"] }, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "Cada coluna sai com a largura declarada, e o texto que passa dela quebra na célula, com a linha na altura do texto")]
    public void Gerar_Colunas_LarguraDeclaradaEQuebraDeTexto()
    {
        byte[] ods = Gerar(new PlanilhaDoResultado(Titulo, "Anexo I", [new("Curso", 50), new("Motivo", 7)], [["Física", "Item 5.1"]]));

        XElement aba = Aba(ods);
        XElement[] colunas = [.. aba.Elements(Table + "table-column")];
        colunas.Select(coluna => Propriedade(ods, coluna.Attribute(Table + "style-name"), "table-column-properties", Style + "column-width"))
            .Should().Equal("50mm", "7mm");
        colunas.Select(coluna => Propriedade(ods, coluna.Attribute(Table + "default-cell-style-name"), "table-cell-properties", Fo + "wrap-option"))
            .Should().Equal("wrap", "wrap");
        aba.Descendants(Table + "table-row").Select(linha =>
                Propriedade(ods, linha.Attribute(Table + "style-name"), "table-row-properties", Style + "use-optimal-row-height"))
            .Should().Equal("true", "true");
    }

    [Fact(DisplayName = "A aba é impressa em A4 deitada")]
    public void Gerar_Pagina_A4Deitada()
    {
        byte[] ods = Gerar(Planilha(["1"]));

        string pagina = Estilo(ods, Aba(ods).Attribute(Table + "style-name")).Attribute(Style + "master-page-name")!.Value;
        XDocument estilos = Parte(ods, "styles.xml");
        string folha = estilos.Descendants(Style + "master-page").Single(item => item.Attribute(Style + "name")!.Value == pagina)
            .Attribute(Style + "page-layout-name")!.Value;
        XElement medidas = estilos.Descendants(Style + "page-layout").Single(item => item.Attribute(Style + "name")!.Value == folha)
            .Element(Style + "page-layout-properties")!;
        (medidas.Attribute(Style + "print-orientation")!.Value, medidas.Attribute(Fo + "page-width")!.Value,
            medidas.Attribute(Fo + "page-height")!.Value).Should().Be(("landscape", "297mm", "210mm"));
    }

    [Fact(DisplayName = "O arquivo informa o título e o português do Brasil, sem autoria")]
    public void Gerar_Metadados_TituloEIdioma()
    {
        byte[] ods = Gerar(Planilha(["1"]));

        XElement dados = Parte(ods, "meta.xml").Root!.Element(Office + "meta")!;
        dados.Elements().Select(static item => (item.Name.LocalName, item.Value)).Should()
            .Equal(("title", Titulo), ("language", "pt-BR"));
        XElement texto = Parte(ods, "styles.xml").Descendants(Style + "text-properties").Should().ContainSingle().Subject;
        (texto.Attribute(Fo + "language")!.Value, texto.Attribute(Fo + "country")!.Value).Should().Be(("pt", "BR"));
    }

    [Theory(DisplayName = "O texto que parece fórmula ou número fica como texto, sem fórmula e sem acréscimo")]
    [InlineData("=1+1")]
    [InlineData("+55 94 0000")]
    [InlineData("-2")]
    [InlineData("@soma(A1)")]
    [InlineData("00000102")]
    [InlineData("<a> & \"b\"")]
    public void Gerar_TextoComCaraDeFormula_FicaComoTexto(string texto)
    {
        XElement celula = Aba(Gerar(Planilha([texto]))).Elements(Table + "table-row").Single().Elements().Single();

        celula.Attributes().Select(static atributo => (atributo.Name, atributo.Value)).Should()
            .Equal((Office + "value-type", "string"));
        Texto(celula).Should().Be(texto);
    }

    [Fact(DisplayName = "Controles, marcas de direção, U+FFFE, U+FFFF e substituto isolado não impedem o arquivo nem ficam nele")]
    public void Gerar_CaracteresInvalidos_SaoRetirados()
    {
        const string invalido = "Nome\u0001 com\uFFFE controle\uFFFF\u202E\uD800 e\tquebra\nde linha";

        byte[] ods = Gerar(new PlanilhaDoResultado(invalido, "Anexo I", [new(invalido, 40)], [[invalido]]));

        const string esperado = "Nome com controle\uFFFD e quebra de linha";
        Aba(ods).Descendants(Table + "table-cell").Select(Texto).Should().Equal(esperado, esperado);
        Parte(ods, "meta.xml").Descendants(Dc + "title").Single().Value.Should().Be(esperado);
    }

    [Theory(DisplayName = "Os espaços seguidos e os das pontas chegam inteiros, sem dois espaços juntos no texto do XML")]
    [InlineData("a b")]
    [InlineData("a    b")]
    [InlineData("  nas duas pontas  ")]
    [InlineData(" ")]
    public void Gerar_EspacosSeguidos_SaoPreservados(string texto)
    {
        XElement celula = Aba(Gerar(Planilha([texto]))).Elements(Table + "table-row").Single().Elements().Single();

        Texto(celula).Should().Be(texto);
        celula.Element(Text + "p")!.Nodes().OfType<XText>().Should()
            .NotContain(static no => no.Value.Contains("  ", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Cinquenta mil linhas saem inteiras, na ordem, num arquivo dentro do tamanho aceito")]
    public void Gerar_CinquentaMilLinhas_SaemTodas()
    {
        const int quantidade = 50_000;
        IEnumerable<IReadOnlyList<string>> linhas = Enumerable.Range(1, quantidade).Select(static numero => (IReadOnlyList<string>)
            [$"{numero}", PersonasDeTeste.NomeKevinCarvalho, $"{numero:D8}", "LI_EP — Escola pública", "700,00", "Não se aplica"]);

        ColunaDaPlanilha[] colunas = [.. new[] { "A", "B", "C", "D", "E", "F" }.Select(static nome => new ColunaDaPlanilha(nome, 40))];

        byte[] ods = Gerar(new PlanilhaDoResultado(Titulo, "Anexo I", colunas, linhas));

        ods.Length.Should().BeLessThan(20 * 1024 * 1024);
        XElement[] gravadas = [.. Aba(ods).Elements(Table + "table-row")];
        gravadas.Should().HaveCount(quantidade);
        Celulas(gravadas[^1])[0].Should().Be("50000");
    }

    [Fact(DisplayName = "O mesmo conteúdo dá os mesmos bytes")]
    public void Gerar_MesmoConteudo_MesmosBytes()
    {
        PlanilhaDoResultado planilha = Planilha(["1", "Física"]);

        Gerar(planilha).Should().Equal(Gerar(planilha));
    }

    [Fact(DisplayName = "O texto que descreve a planilha não leva o que ela tem, que pode ser dado de pessoa")]
    public void ToString_ComNomeDePessoa_SoQuantidades() =>
        Planilha([PersonasDeTeste.NomeKevinCarvalho]).ToString().Should().Be("PlanilhaDoResultado com 1 coluna(s)");

    private static PlanilhaDoResultado Planilha(params IReadOnlyList<string>[] linhas) =>
        new(Titulo, "Anexo I", new ColunaDaPlanilha[] { new("Posição", 20), new("Curso", 50) }[..linhas[0].Count], linhas);

    private static byte[] Gerar(PlanilhaDoResultado planilha) => new GeradorDePlanilhaOds().Gerar(planilha);

    private static ushort Numero(byte[] ods, int posicao) => BinaryPrimitives.ReadUInt16LittleEndian(ods.AsSpan(posicao));
}
