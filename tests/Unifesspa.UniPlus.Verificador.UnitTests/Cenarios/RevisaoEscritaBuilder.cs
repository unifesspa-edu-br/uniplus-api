namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Globalization;
using System.IO.Compression;
using System.Text;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

internal enum FormaDasTabelas
{
    AsDuas,
    SoClassica,
    SoStream,
    Nenhuma,
}

internal enum LugarNaRevisao
{
    Comeco,
    DepoisDosObjetos,
    AntesDoTrailer,
    AntesDoStartxref,
    AntesDoEof,
    DepoisDoEof,
}

/// <param name="Tipo">0 para objeto livre, 1 para objeto em uso; na clássica, viram <c>f</c> e <c>n</c>.</param>
internal sealed record EntradaEscrita(int Tipo, long Destino, int Geracao);

/// <summary>
/// Uma revisão escrita à mão. Sem outra indicação, tem a forma medida em arquivos assinados: catálogo e página
/// redefinidos, campo, dicionário da assinatura com 32.768 algarismos, formulário, imagem e, por último, o stream de
/// referências, seguido da tabela clássica, para a qual o <c>startxref</c> aponta.
/// </summary>
internal sealed class RevisaoEscritaBuilder
{
    private readonly int _posicao;
    private readonly EstadoDePartida _anterior;
    private readonly List<(int Numero, string Escrito)> _objetos;
    private readonly Dictionary<string, string?> _valoresDaClassica = [];
    private readonly Dictionary<string, string?> _valoresDoStream = [];
    private readonly List<Action<SortedDictionary<int, EntradaEscrita>>> _entradasDaClassica =
        [static entradas => entradas[0] = new EntradaEscrita(0, 0, 65535)];

    private readonly List<Action<SortedDictionary<int, EntradaEscrita>>> _entradasDoStream = [];
    private readonly Dictionary<LugarNaRevisao, string> _textos = new() { [LugarNaRevisao.DepoisDoEof] = "\n" };
    private readonly StringBuilder _escrito = new();
    private readonly SortedDictionary<int, EntradaEscrita> _posicoes = [];
    private FormaDasTabelas _forma;
    private int[] _larguras = [1, 3, 0];
    private bool _startxrefNoStream;
    private int? _startxref;
    private int? _numeroDoStream;
    private Func<byte[], byte[]> _mudancaDoConteudo = static bytes => bytes;
    private Func<byte[], byte[]> _mudancaDoCompactado = static bytes => bytes;
    private Func<string, string> _mudancaDaLinha = static linha => linha;

    public RevisaoEscritaBuilder(int posicao, EstadoDePartida anterior)
    {
        _posicao = posicao;
        _anterior = anterior;
        _objetos = ObjetosDaAssinatura(anterior.Trailer.Size);
        EstadoFinal = anterior;
    }

    public int PrimeiroNumeroNovo => _anterior.Trailer.Size;

    public int NumeroDoStream => _numeroDoStream ?? Math.Max(PrimeiroNumeroNovo, _objetos.Select(static objeto => objeto.Numero).DefaultIfEmpty().Max() + 1);

    public EstadoDePartida EstadoFinal { get; private set; }

    private int Size => TemStream ? NumeroDoStream + 1 : NumeroDoStream;

    private bool TemStream => _forma is FormaDasTabelas.AsDuas or FormaDasTabelas.SoStream;

    public RevisaoEscritaBuilder Com(FormaDasTabelas forma)
    {
        _forma = forma;
        return this;
    }

    public RevisaoEscritaBuilder SemObjetos()
    {
        _objetos.Clear();
        return this;
    }

    public RevisaoEscritaBuilder ComObjeto(int numero, string valor) => ComObjetoEscrito(numero, Objeto(numero, valor));

    /// <summary>Troca o objeto de mesmo número, ou o acrescenta, com a escrita inteira dada pelo teste.</summary>
    public RevisaoEscritaBuilder ComObjetoEscrito(int numero, string escrito)
    {
        _objetos.RemoveAll(objeto => objeto.Numero == numero);
        _objetos.Add((numero, escrito));
        return this;
    }

    public RevisaoEscritaBuilder ComObjetoRepetido(int numero)
    {
        _objetos.Add(_objetos.Find(objeto => objeto.Numero == numero));
        return this;
    }

    public RevisaoEscritaBuilder ComValorNaClassica(string chave, string? valor)
    {
        _valoresDaClassica[chave] = valor;
        return this;
    }

    public RevisaoEscritaBuilder ComValorNoStream(string chave, string? valor)
    {
        _valoresDoStream[chave] = valor;
        return this;
    }

    public RevisaoEscritaBuilder ComValor(string chave, string? valor) =>
        ComValorNaClassica(chave, valor).ComValorNoStream(chave, valor);

    /// <summary>Põe a entrada na tabela clássica, no lugar da que houver; nula, só retira a que houver.</summary>
    public RevisaoEscritaBuilder ComEntradaNaClassica(int numero, EntradaEscrita? entrada)
    {
        _entradasDaClassica.Add(entradas => Trocar(entradas, numero, entrada));
        return this;
    }

    /// <summary>Põe a entrada na tabela de stream, no lugar da que houver; nula, só retira a que houver.</summary>
    public RevisaoEscritaBuilder ComEntradaNoStream(int numero, EntradaEscrita? entrada)
    {
        _entradasDoStream.Add(entradas => Trocar(entradas, numero, entrada));
        return this;
    }

    public RevisaoEscritaBuilder ComEntradaMudadaNaClassica(int numero, Func<EntradaEscrita, EntradaEscrita> mudanca)
    {
        _entradasDaClassica.Add(entradas => entradas[numero] = mudanca(entradas[numero]));
        return this;
    }

    public RevisaoEscritaBuilder ComEntradaMudadaNoStream(int numero, Func<EntradaEscrita, EntradaEscrita> mudanca)
    {
        _entradasDoStream.Add(entradas => entradas[numero] = mudanca(entradas[numero]));
        return this;
    }

    public RevisaoEscritaBuilder ComLinhaDaClassica(Func<string, string> mudanca)
    {
        _mudancaDaLinha = mudanca;
        return this;
    }

    public RevisaoEscritaBuilder ComLarguras(params int[] larguras)
    {
        _larguras = larguras;
        return this;
    }

    public RevisaoEscritaBuilder ComConteudoDoStream(Func<byte[], byte[]> mudanca)
    {
        _mudancaDoConteudo = mudanca;
        return this;
    }

    public RevisaoEscritaBuilder ComStreamCompactado(Func<byte[], byte[]> mudanca)
    {
        _mudancaDoCompactado = mudanca;
        return this;
    }

    public RevisaoEscritaBuilder ComNumeroDoStream(int numero)
    {
        _numeroDoStream = numero;
        return this;
    }

    public RevisaoEscritaBuilder ComStartxrefNoStream()
    {
        _startxrefNoStream = true;
        return this;
    }

    public RevisaoEscritaBuilder ComStartxref(int destino)
    {
        _startxref = destino;
        return this;
    }

    public RevisaoEscritaBuilder ComTexto(LugarNaRevisao lugar, string texto)
    {
        _textos[lugar] = texto;
        return this;
    }

    public string Build()
    {
        EscreverTexto(LugarNaRevisao.Comeco);
        _objetos.ForEach(objeto => EscreverObjeto(objeto.Numero, objeto.Escrito));
        int doStream = _posicao + _escrito.Length;
        EscreverStream();
        EscreverTexto(LugarNaRevisao.DepoisDosObjetos);
        int daClassica = _posicao + _escrito.Length;
        EscreverClassica();
        EscreverFim(_startxref ?? (_startxrefNoStream || _forma == FormaDasTabelas.SoStream ? doStream : daClassica));

        return _escrito.ToString();
    }

    private static List<(int Numero, string Escrito)> ObjetosDaAssinatura(int novo) =>
    [
        (1, Objeto(1, $"<</Type/Catalog/Pages 4 0 R/AcroForm<</Fields[{novo} 0 R]/SigFlags 3>>>>")),
        (3, Objeto(3, $"<</Type/Page/Parent 4 0 R/MediaBox[0 0 595.28 841.89]/Annots[{novo} 0 R]>>")),
        (novo, Objeto(novo, $"<</Type/Annot/Subtype/Widget/FT/Sig/T(Assinatura)/V {novo + 1} 0 R/AP<</N {novo + 2} 0 R>>>>")),
        (novo + 1, Objeto(novo + 1, $"<</Type/Sig/ByteRange[0 10 20 30]/Contents<{new string('0', 32_768)}>>>")),
        (novo + 2, Objeto(novo + 2, $"<</Subtype/Form/Resources<</XObject<</I {novo + 3} 0 R>>>>/Length 5>>stream\n/I Do\nendstream")),
        (novo + 3, Objeto(novo + 3, "<</Subtype/Image/Width 1/Height 1/Length 3>>stream\r\nRGB\r\nendstream")),
    ];

    private static string Objeto(int numero, string valor) => $"{numero} 0 obj\n{valor}\nendobj\n";

    /// <summary>As faixas de números seguidos, cada uma com o primeiro número e as entradas dela.</summary>
    private static IEnumerable<(int Primeiro, EntradaEscrita[] Entradas)> Faixas(SortedDictionary<int, EntradaEscrita> entradas) =>
        entradas.Select(static (entrada, ordem) => (entrada, ordem))
            .GroupBy(static item => item.entrada.Key - item.ordem)
            .Select(static faixa => (faixa.First().entrada.Key, faixa.Select(static item => item.entrada.Value).ToArray()));

    private static string Dicionario(Dictionary<string, string?> valores, Dictionary<string, string?> mudancas) =>
        $"<<{string.Concat(valores.Where(valor => !mudancas.ContainsKey(valor.Key)).Concat(mudancas)
            .Where(static valor => valor.Value is not null).Select(static valor => $"/{valor.Key} {valor.Value}"))}>>";

    private void EscreverFim(int startxref)
    {
        EscreverTexto(LugarNaRevisao.AntesDoStartxref);
        _escrito.Append(CultureInfo.InvariantCulture, $"startxref\n{startxref}\n");
        EscreverTexto(LugarNaRevisao.AntesDoEof);
        _escrito.Append("%%EOF");
        EscreverTexto(LugarNaRevisao.DepoisDoEof);
        EstadoFinal = new EstadoDePartida(startxref, _anterior.Trailer with { Size = Size });
    }

    private void EscreverTexto(LugarNaRevisao lugar) => _escrito.Append(_textos.GetValueOrDefault(lugar));

    private void EscreverObjeto(int numero, string escrito)
    {
        _posicoes[numero] = new EntradaEscrita(1, _posicao + _escrito.Length, 0);
        _escrito.Append(escrito);
    }

    private void EscreverStream()
    {
        if (!TemStream)
        {
            return;
        }

        _posicoes[NumeroDoStream] = new EntradaEscrita(1, _posicao + _escrito.Length, 0);
        (int Primeiro, EntradaEscrita[] Entradas)[] faixas = [.. Faixas(ComMudancas(_entradasDoStream))];
        byte[] conteudo = _mudancaDoConteudo([.. faixas.SelectMany(static faixa => faixa.Entradas).SelectMany(EmBytes)]);
        byte[] compactado = _mudancaDoCompactado(Compactar(conteudo));
        string dicionario = Dicionario(ValoresDoStream(faixas, compactado.Length), _valoresDoStream);
        _escrito.Append(Objeto(NumeroDoStream, $"{dicionario}stream\n{Encoding.Latin1.GetString(compactado)}\nendstream"));
    }

    private Dictionary<string, string?> ValoresDoStream((int Primeiro, EntradaEscrita[] Entradas)[] faixas, int tamanho) =>
        new(ValoresDoTrailer())
        {
            ["Type"] = "/XRef",
            ["W"] = $"[{string.Join(' ', _larguras)}]",
            ["Index"] = $"[{string.Join(' ', faixas.Select(static faixa => $"{faixa.Primeiro} {faixa.Entradas.Length}"))}]",
            ["Filter"] = "/FlateDecode",
            ["Length"] = $"{tamanho}",
        };

    private void EscreverClassica()
    {
        if (_forma is FormaDasTabelas.SoStream or FormaDasTabelas.Nenhuma)
        {
            return;
        }

        _escrito.Append("xref\n");
        foreach ((int primeiro, EntradaEscrita[] entradas) in Faixas(ComMudancas(_entradasDaClassica)))
        {
            _escrito.Append(CultureInfo.InvariantCulture, $"{primeiro} {entradas.Length}\n").AppendJoin(string.Empty, entradas.Select(EmLinha));
        }

        EscreverTexto(LugarNaRevisao.AntesDoTrailer);
        _escrito.Append(CultureInfo.InvariantCulture, $"trailer\n{Dicionario(ValoresDoTrailer(), _valoresDaClassica)}\n");
    }

    private Dictionary<string, string?> ValoresDoTrailer() => new()
    {
        ["Size"] = $"{Size}",
        ["Prev"] = $"{_anterior.Startxref}",
        ["Root"] = $"{_anterior.Trailer.Root.NumeroDoObjeto} 0 R",
        ["Info"] = _anterior.Trailer.Info is { } info ? $"{info.NumeroDoObjeto} 0 R" : null,
        ["ID"] = _anterior.Trailer.PrimeiroId is { } id ? $"[<{Convert.ToHexString(id.Bytes.Span)}><{_posicao:X8}>]" : null,
    };

    private static void Trocar(SortedDictionary<int, EntradaEscrita> entradas, int numero, EntradaEscrita? entrada)
    {
        entradas.Remove(numero);
        if (entrada is not null)
        {
            entradas.Add(numero, entrada);
        }
    }

    private SortedDictionary<int, EntradaEscrita> ComMudancas(List<Action<SortedDictionary<int, EntradaEscrita>>> mudancas)
    {
        SortedDictionary<int, EntradaEscrita> entradas = new(_posicoes);
        mudancas.ForEach(mudanca => mudanca(entradas));

        return entradas;
    }

    private string EmLinha(EntradaEscrita entrada) =>
        _mudancaDaLinha($"{entrada.Destino:D10} {entrada.Geracao:D5} {(entrada.Tipo == 1 ? 'n' : 'f')} \n");

    private IEnumerable<byte> EmBytes(EntradaEscrita entrada) =>
        _larguras.Zip([entrada.Tipo, entrada.Destino, entrada.Geracao, 0L])
            .SelectMany(static campo => Enumerable.Range(1, campo.First).Select(ordem => (byte)(campo.Second >> (8 * (campo.First - ordem)))));

    private static byte[] Compactar(byte[] bytes)
    {
        using MemoryStream destino = new();
        using (ZLibStream compactacao = new(destino, CompressionLevel.Optimal))
        {
            compactacao.Write(bytes);
        }

        return destino.ToArray();
    }
}
