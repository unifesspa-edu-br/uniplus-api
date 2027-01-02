namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using System.Collections.Frozen;
using System.Globalization;
using System.IO.Compression;

using Unifesspa.UniPlus.Verificador.Pdf;

using static Unifesspa.UniPlus.Verificador.Pdf.LeitorDeValoresDoPdf;

/// <summary>
/// A tabela de uma revisão, que diz onde cada objeto dela começa. O PDF a escreve de duas formas, a clássica e a de
/// stream, e as duas são lidas aqui para a mesma representação.
/// </summary>
public sealed class TabelaDeReferencias
{
    public const int MaiorQuantidadeDeEntradasNoStream = 64;
    public const int MaiorStreamEmBytes = 64 * 1024;

    private const int TamanhoDaEntradaClassica = 20;

    private static readonly FrozenSet<string> ChavesDoTrailer = FrozenSet.Create("Size", "Prev", "Root", "Info", "ID");
    private static readonly FrozenSet<string> ChavesDoStream =
        FrozenSet.Create("Type", "Size", "W", "Index", "Prev", "Root", "Info", "ID", "Filter", "Length");

    private readonly Dictionary<int, Entrada> _entradas = [];

    private TabelaDeReferencias(int posicao, IEnumerable<(int Numero, Entrada Entrada)> entradas, ValorDoPdf.Dicionario trailer)
    {
        Posicao = posicao;
        Prev = trailer.InteiroObrigatorio("Prev");
        Trailer = DadosDoTrailer.De(trailer);
        foreach ((int numero, Entrada entrada) in entradas)
        {
            Exigir(_entradas.TryAdd(numero, entrada));
        }
    }

    /// <summary>Onde a tabela começa no arquivo.</summary>
    public int Posicao { get; }

    /// <summary>A posição que ela declara para a tabela da revisão anterior.</summary>
    public int Prev { get; }

    public DadosDoTrailer Trailer { get; }

    private bool ObjetoZeroELivre => !_entradas.TryGetValue(0, out Entrada zero) || zero is { EmUso: false, Destino: 0 };

    /// <summary>Lê a forma clássica, a partir do que vem depois da palavra <c>xref</c>.</summary>
    /// <exception cref="FormatException">Quando a tabela não tem a forma prevista.</exception>
    public static TabelaDeReferencias LerClassica(LeitorDeValoresDoPdf leitor, int posicao)
    {
        ArgumentNullException.ThrowIfNull(leitor);
        List<(int, Entrada)> entradas = [];
        while (!leitor.ConsumirPalavra("trailer"u8))
        {
            LerFaixaClassica(leitor, entradas);
        }

        ValorDoPdf.Dicionario? trailer = leitor.LerValor() as ValorDoPdf.Dicionario;
        Exigir(trailer is not null && trailer.Valores.Keys.All(ChavesDoTrailer.Contains));

        return new TabelaDeReferencias(posicao, entradas, trailer);
    }

    /// <summary>Lê a forma de stream, o único que o sistema descompacta.</summary>
    /// <exception cref="FormatException">Quando a tabela não tem a forma prevista.</exception>
    public static TabelaDeReferencias LerStream(ValorDoPdf.StreamDoPdf stream, int posicao)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValorDoPdf.Dicionario dados = stream.Dados;
        Exigir(dados.Valores.Keys.All(ChavesDoStream.Contains));
        Exigir(dados.Obrigatorio<ValorDoPdf.Nome>("Filter").Valor == "FlateDecode");
        Exigir(stream.Conteudo.Length <= MaiorStreamEmBytes);
        int[] larguras = dados.InteirosObrigatorios("W");
        Exigir(larguras is [1, >= 2 and <= 4, >= 0 and <= 2]);
        int[] numeros = NumerosDeclarados(dados);
        int tamanhoDaEntrada = larguras.Sum();
        byte[] descompactado = Descompactar(stream.Conteudo, numeros.Length * tamanhoDaEntrada);

        return new TabelaDeReferencias(
            posicao, numeros.Zip(descompactado.Chunk(tamanhoDaEntrada).Select(bytes => LerEntradaDoStream(bytes, larguras[1]))), dados);
    }

    /// <summary>
    /// Diz se a tabela declara todos os objetos da revisão, e só eles, nas posições em que estão, e se parte do fim da
    /// revisão anterior. O stream de referências pode não declarar a si mesmo, mas o número dele também é menor que o Size.
    /// </summary>
    public bool CorrespondeA(IReadOnlyList<ObjetoDoPdf> objetos, EstadoDePartida anterior)
    {
        ArgumentNullException.ThrowIfNull(objetos);
        ArgumentNullException.ThrowIfNull(anterior);
        Dictionary<int, Entrada> esperadas =
            objetos.ToDictionary(static objeto => objeto.Numero, static objeto => new Entrada(EmUso: true, objeto.Inicio, Geracao: 0));

        return ObjetoZeroELivre
            && ContemAsEntradasDe(_entradas, esperadas)
            && objetos.All(objeto => _entradas.ContainsKey(objeto.Numero) || objeto.Inicio == Posicao)
            && objetos.All(objeto => objeto.Numero < Trailer.Size)
            && Continua(anterior);
    }

    /// <summary>
    /// Compara esta tabela, a clássica, com a de stream da mesma revisão. Só podem faltar em uma delas a entrada do objeto
    /// zero e, na de stream, a do próprio stream.
    /// </summary>
    public bool DeclaraOMesmoQue(TabelaDeReferencias doStream)
    {
        ArgumentNullException.ThrowIfNull(doStream);

        return Prev == doStream.Prev
            && Trailer == doStream.Trailer
            && doStream.ObjetoZeroELivre
            && ContemAsEntradasDe(doStream._entradas, _entradas)
            && _entradas.All(entrada =>
                entrada.Key == 0 || doStream._entradas.ContainsKey(entrada.Key) || entrada.Value.Destino == doStream.Posicao);
    }

    /// <summary>Diz se cada entrada da tabela, fora a do objeto zero, está entre as esperadas e é igual.</summary>
    private static bool ContemAsEntradasDe(Dictionary<int, Entrada> daTabela, Dictionary<int, Entrada> esperadas) =>
        daTabela.All(entrada =>
            entrada.Key == 0 || (esperadas.TryGetValue(entrada.Key, out Entrada esperada) && esperada == entrada.Value));

    private bool Continua(EstadoDePartida anterior) =>
        Prev == anterior.Startxref
        && Trailer.Size >= anterior.Trailer.Size
        && Trailer with { Size = anterior.Trailer.Size } == anterior.Trailer;

    private static void LerFaixaClassica(LeitorDeValoresDoPdf leitor, List<(int, Entrada)> entradas)
    {
        int primeiro = leitor.LerInteiro();
        int quantidade = leitor.LerInteiro();
        leitor.PularEspacos();
        for (int ordem = 0; ordem < quantidade; ordem++)
        {
            entradas.Add((primeiro + ordem, LerEntradaClassica(leitor)));
        }
    }

    private static Entrada LerEntradaClassica(LeitorDeValoresDoPdf leitor)
    {
        ReadOnlySpan<byte> linha = leitor.LerBytes(TamanhoDaEntradaClassica).Span;
        Exigir(linha[10] == (byte)' ' && linha[16] == (byte)' ' && linha[17] is (byte)'n' or (byte)'f');
        Exigir(linha[18..].SequenceEqual(" \n"u8) || linha[18..].SequenceEqual(" \r"u8) || linha[18..].SequenceEqual("\r\n"u8));

        return new Entrada(EmUso: linha[17] == (byte)'n', LerAlgarismos(linha[..10]), (int)LerAlgarismos(linha[11..16]));
    }

    private static long LerAlgarismos(ReadOnlySpan<byte> escrito)
    {
        // O TryParse aceita bytes nulos depois dos algarismos.
        Exigir(!escrito.ContainsAnyExceptInRange((byte)'0', (byte)'9'));
        Exigir(long.TryParse(escrito, NumberStyles.None, CultureInfo.InvariantCulture, out long numero));

        return numero;
    }

    private static int[] NumerosDeclarados(ValorDoPdf.Dicionario dados)
    {
        int[] faixas = dados.Valores.ContainsKey("Index")
            ? dados.InteirosObrigatorios("Index")
            : [0, dados.InteiroObrigatorio("Size")];
        int[][] primeiroEQuantidade = [.. faixas.Chunk(2)];
        Exigir(faixas.Length % 2 == 0);
        Exigir(primeiroEQuantidade.Sum(static faixa => (long)faixa[1]) <= MaiorQuantidadeDeEntradasNoStream);
        Exigir(primeiroEQuantidade.All(static faixa => (long)faixa[0] + faixa[1] <= int.MaxValue));

        return [.. primeiroEQuantidade.SelectMany(static faixa => Enumerable.Range(faixa[0], faixa[1]))];
    }

    /// <summary>Descompacta exatamente o tamanho previsto; a leitura para no primeiro byte a mais.</summary>
    /// <remarks>
    /// O que sobra depois do fim dos dados compactados é aceito: está dentro do tamanho que o stream declara e não altera a
    /// tabela lida.
    /// </remarks>
    private static byte[] Descompactar(ReadOnlyMemory<byte> compactado, int tamanhoPrevisto)
    {
        using DadosCompactados origem = new(compactado.ToArray());
        using ZLibStream leitura = new(origem, CompressionMode.Decompress);
        byte[] bytes = new byte[tamanhoPrevisto + 1];
        Exigir(leitura.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) == tamanhoPrevisto);

        return bytes[..tamanhoPrevisto];
    }

    private static Entrada LerEntradaDoStream(byte[] bytes, int larguraDoDestino)
    {
        Exigir(bytes[0] is 0 or 1);

        return new Entrada(
            EmUso: bytes[0] == 1,
            LerInteiro(bytes.AsSpan(1, larguraDoDestino)),
            (int)LerInteiro(bytes.AsSpan(1 + larguraDoDestino)));
    }

    private static long LerInteiro(ReadOnlySpan<byte> bytes)
    {
        long inteiro = 0;
        foreach (byte parte in bytes)
        {
            inteiro = (inteiro << 8) | parte;
        }

        return inteiro;
    }

    /// <param name="Destino">Onde o objeto começa, ou o número do próximo objeto livre quando a entrada é de objeto livre.</param>
    private readonly record struct Entrada(bool EmUso, long Destino, int Geracao);

    /// <summary>
    /// Os bytes a descompactar. Quem descompacta só pede mais bytes enquanto não chega ao fim dos dados compactados; pedir
    /// depois do último byte significa que esse fim não está no stream.
    /// </summary>
    private sealed class DadosCompactados(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override int Read(byte[] buffer, int offset, int count)
        {
            Exigir(Position < Length);

            return base.Read(buffer, offset, count);
        }
    }
}
