namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Globalization;
using System.IO.Compression;
using System.Text;

/// <summary>
/// Um PDF gerado pequeno. O objeto 1 é o catálogo, o 2 é o Info, e as páginas são os objetos 3, 5 e 8: a primeira sem
/// anotações, a segunda com a lista de anotações em objeto separado e a terceira com a lista na própria página.
/// </summary>
internal sealed class PdfGeradoBuilder
{
    private const string Pagina = "<</Type/Page/Parent 4 0 R/MediaBox[0 0 595.28 841.89]";

    private readonly SortedDictionary<int, string> _objetos = new()
    {
        [1] = "<</Type/Catalog/Pages 4 0 R/Lang(pt-BR)>>",
        [2] = "<</Title(Resultado)>>",
        [3] = $"{Pagina}>>",
        [4] = "<</Type/Pages/Kids[3 0 R 5 0 R 8 0 R]/Count 3>>",
        [5] = $"{Pagina}/Annots 6 0 R>>",
        [6] = "[7 0 R]",
        [7] = "<</Type/Annot/Subtype/Link/Rect[1 2 3 4]>>",
        [8] = $"{Pagina}/Annots[9 0 R]>>",
        [9] = "<</Type/Annot/Subtype/Link/Rect[5 6 7 8]>>",
    };

    private string _final = "/Root 1 0 R/Info 2 0 R/ID[<A1B2><A1B2>]";

    public PdfGeradoBuilder ComObjeto(int numero, string valor)
    {
        _objetos[numero] = valor;
        return this;
    }

    /// <summary>Troca o que o fim do arquivo declara, fora a quantidade de objetos.</summary>
    public PdfGeradoBuilder ComFinal(string valores)
    {
        _final = valores;
        return this;
    }

    /// <summary>Com os objetos gravados um a um e a tabela de referências clássica.</summary>
    public byte[] Build()
    {
        StringBuilder escrito = new("%PDF-1.7\n");
        string entradas = string.Concat(_objetos.Select(objeto => $"{Escrever(escrito, objeto.Key, objeto.Value):D10} 00000 n \n"));
        int startxref = escrito.Length;
        escrito.Append(CultureInfo.InvariantCulture, $"xref\n0 {_objetos.Count + 1}\n0000000000 65535 f \n{entradas}");
        escrito.Append(CultureInfo.InvariantCulture, $"trailer\n<</Size {_objetos.Count + 1}{_final}>>\n");

        return ComFim(escrito, startxref);
    }

    /// <summary>Com todos os objetos dentro de um stream compactado e a tabela de referências também em stream.</summary>
    public byte[] BuildComObjetosEmStream()
    {
        int doStream = _objetos.Count + 1;
        StringBuilder escrito = new("%PDF-1.7\n");
        int posicao = Escrever(escrito, doStream, StreamDosObjetos());
        int startxref = escrito.Length;
        byte[] entradas = [.. EntradasDoStream(doStream, posicao, startxref).SelectMany(static entrada => entrada)];
        Escrever(escrito, doStream + 1, Stream($"/Type/XRef/W[1 2 1]/Size {doStream + 2}{_final}", entradas));

        return ComFim(escrito, startxref);
    }

    private string StreamDosObjetos()
    {
        StringBuilder valores = new();
        string posicoes = string.Concat(_objetos.Select(objeto => $"{objeto.Key} {Acrescentar(valores, objeto.Value)} "));

        return Stream(
            $"/Type/ObjStm/N {_objetos.Count}/First {posicoes.Length}", Encoding.Latin1.GetBytes($"{posicoes}{valores}"));
    }

    private IEnumerable<byte[]> EntradasDoStream(int doStream, int posicao, int startxref) =>
    [
        [0, 0, 0, 0],
        .. _objetos.Select((_, ordem) => new byte[] { 2, 0, (byte)doStream, (byte)ordem }),
        [1, (byte)(posicao >> 8), (byte)posicao, 0],
        [1, (byte)(startxref >> 8), (byte)startxref, 0],
    ];

    private static int Escrever(StringBuilder escrito, int numero, string valor) =>
        Acrescentar(escrito, $"{numero} 0 obj\n{valor}\nendobj");

    private static int Acrescentar(StringBuilder escrito, string valor)
    {
        int posicao = escrito.Length;
        escrito.Append(valor).Append('\n');

        return posicao;
    }

    private static byte[] ComFim(StringBuilder escrito, int startxref) =>
        Encoding.Latin1.GetBytes(escrito.Append(CultureInfo.InvariantCulture, $"startxref\n{startxref}\n%%EOF\n").ToString());

    private static string Stream(string dados, byte[] conteudo)
    {
        using MemoryStream destino = new();
        using (ZLibStream compactacao = new(destino, CompressionLevel.Optimal))
        {
            compactacao.Write(conteudo);
        }

        string compactado = Encoding.Latin1.GetString(destino.ToArray());
        return $"<<{dados}/Filter/FlateDecode/Length {compactado.Length}>>stream\n{compactado}\nendstream";
    }
}
