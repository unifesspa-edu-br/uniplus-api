namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

/// <summary>
/// Lê, um a um e na ordem do arquivo, os elementos da escrita do PDF. É mais estrito que os programas de leitura: o que
/// não tem a forma esperada lança <see cref="FormatException"/>, e comentário não é aceito.
/// </summary>
/// <param name="arquivo">O arquivo inteiro; as posições são contadas do começo dele.</param>
/// <param name="posicao">Onde a leitura começa. Nada antes dela é lido.</param>
public sealed class LeitorDeValoresDoPdf(ReadOnlyMemory<byte> arquivo, int posicao)
{
    /// <summary>Quantas listas e dicionários podem estar um dentro do outro.</summary>
    public const int MaiorQuantidadeDeNiveis = 32;

    /// <summary>Quantos valores um leitor lê, contados também os que estão dentro de listas e dicionários.</summary>
    public const int MaiorQuantidadeDeValores = 10_000;

    /// <summary>O maior texto hexadecimal, já decodificado: é onde fica o bloco da assinatura.</summary>
    public const int MaiorTextoHexadecimalEmBytes = 128 * 1024;

    // Até este tamanho o decimal guarda todos os algarismos; além dele, arredonda.
    private const int MaiorNumeroEmCaracteres = 28;

    private static readonly SearchValues<byte> Espacos = SearchValues.Create("\0\t\n\f\r "u8);
    private static readonly SearchValues<byte> FimDePalavra = SearchValues.Create("\0\t\n\f\r ()<>[]{}/%"u8);

    private int _valoresLidos;

    public int Posicao { get; private set; } = posicao;

    /// <summary>Diz se o byte anterior à posição atual é de quebra de linha.</summary>
    public bool EstaNoComecoDaLinha => Posicao > 0 && arquivo.Span[Posicao - 1] is (byte)'\n' or (byte)'\r';

    private ReadOnlySpan<byte> Resto => arquivo.Span[Posicao..];

    /// <exception cref="FormatException">Quando a condição da forma prevista não é cumprida.</exception>
    internal static void Exigir([DoesNotReturnIf(false)] bool condicao)
    {
        if (!condicao)
        {
            throw new FormatException("O trecho acrescentado ao PDF não tem a forma prevista.");
        }
    }

    public ValorDoPdf LerValor() => LerValor(nivel: 1);

    public void PularEspacos()
    {
        int espacos = Resto.IndexOfAnyExcept(Espacos);
        Posicao = espacos < 0 ? arquivo.Length : Posicao + espacos;
    }

    /// <summary>Diz se o que vem depois dos espaços começa por um algarismo.</summary>
    public bool ProximoEAlgarismo()
    {
        PularEspacos();
        return Resto is [>= (byte)'0' and <= (byte)'9', ..];
    }

    /// <summary>Avança só quando a próxima palavra, depois dos espaços, é a esperada.</summary>
    public bool ConsumirPalavra(ReadOnlySpan<byte> esperada)
    {
        int antes = Posicao;
        if (ProximaPalavra().SequenceEqual(esperada))
        {
            return true;
        }

        Posicao = antes;
        return false;
    }

    public void ExigirPalavra(ReadOnlySpan<byte> esperada) => Exigir(ConsumirPalavra(esperada));

    /// <summary>Exige os bytes logo na posição atual, sem pular espaços.</summary>
    public void ExigirBytes(ReadOnlySpan<byte> esperados) => Exigir(ConsumirBytes(esperados));

    /// <summary>Exige ao menos um espaço ou quebra de linha na posição atual, sem avançar.</summary>
    public void ExigirEspaco() => Exigir(!Resto.IsEmpty && Espacos.Contains(Resto[0]));

    /// <summary>O próximo inteiro, escrito só com algarismos.</summary>
    public int LerInteiro()
    {
        Exigir(EInteiro(ProximaPalavra(), out int inteiro));
        return inteiro;
    }

    public bool ConsumirQuebraDeLinha() => ConsumirBytes("\r\n"u8) || ConsumirBytes("\n"u8) || ConsumirBytes("\r"u8);

    public ReadOnlyMemory<byte> LerBytes(int quantidade)
    {
        Exigir(quantidade <= arquivo.Length - Posicao);
        Posicao += quantidade;

        return arquivo.Slice(Posicao - quantidade, quantidade);
    }

    public bool ConsumirBytes(ReadOnlySpan<byte> esperados)
    {
        bool encontrou = Resto.StartsWith(esperados);
        Posicao += encontrou ? esperados.Length : 0;

        return encontrou;
    }

    private static bool EInteiro(ReadOnlySpan<byte> palavra, out int inteiro) =>
        int.TryParse(palavra, NumberStyles.None, CultureInfo.InvariantCulture, out inteiro);

    private bool ConsumirDepoisDosEspacos(ReadOnlySpan<byte> esperados)
    {
        PularEspacos();
        return ConsumirBytes(esperados);
    }

    private ReadOnlySpan<byte> ProximaPalavra()
    {
        PularEspacos();
        return LerPalavra();
    }

    private ReadOnlySpan<byte> LerPalavra()
    {
        int tamanho = Resto.IndexOfAny(FimDePalavra);
        return LerBytes(tamanho < 0 ? Resto.Length : tamanho).Span;
    }

    private ValorDoPdf LerValor(int nivel)
    {
        Exigir(++_valoresLidos <= MaiorQuantidadeDeValores);
        PularEspacos();

        return Resto switch
        {
            [(byte)'<', (byte)'<', ..] => LerDicionario(nivel),
            [(byte)'[', ..] => LerLista(nivel),
            [(byte)'<', ..] => LerTextoHexadecimal(),
            [(byte)'(', ..] => LerTextoEntreParenteses(),
            [(byte)'/', ..] => LerNome(),
            [(byte)'t' or (byte)'f' or (byte)'n', ..] => LerConstante(),
            _ => LerReferenciaOuNumero(),
        };
    }

    private ValorDoPdf LerConstante()
    {
        if (ConsumirPalavra("null"u8))
        {
            return new ValorDoPdf.Nulo();
        }

        bool verdadeiro = ConsumirPalavra("true"u8);
        Exigir(verdadeiro || ConsumirPalavra("false"u8));

        return new ValorDoPdf.Booleano(verdadeiro);
    }

    private ValorDoPdf.Dicionario LerDicionario(int nivel)
    {
        Exigir(nivel <= MaiorQuantidadeDeNiveis);
        ExigirBytes("<<"u8);
        Dictionary<string, ValorDoPdf> valores = new(StringComparer.Ordinal);
        while (!ConsumirDepoisDosEspacos(">>"u8))
        {
            Exigir(valores.TryAdd(LerNome().Valor, LerValor(nivel + 1)));
        }

        return new ValorDoPdf.Dicionario(valores);
    }

    private ValorDoPdf.Lista LerLista(int nivel)
    {
        Exigir(nivel <= MaiorQuantidadeDeNiveis);
        ExigirBytes("["u8);
        List<ValorDoPdf> itens = [];
        while (!ConsumirDepoisDosEspacos("]"u8))
        {
            itens.Add(LerValor(nivel + 1));
        }

        return new ValorDoPdf.Lista(itens);
    }

    private ValorDoPdf LerReferenciaOuNumero()
    {
        int antes = Posicao;
        if (EInteiro(LerPalavra(), out int numero) && EInteiro(ProximaPalavra(), out int geracao) && ConsumirPalavra("R"u8))
        {
            return new ValorDoPdf.Referencia(numero, geracao);
        }

        Posicao = antes;
        return LerNumero();
    }

    private ValorDoPdf.Numero LerNumero()
    {
        const NumberStyles SinalEPonto = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        ReadOnlySpan<byte> palavra = LerPalavra();
        Exigir(palavra.Length <= MaiorNumeroEmCaracteres);
        Exigir(decimal.TryParse(palavra, SinalEPonto, CultureInfo.InvariantCulture, out decimal numero));

        return new ValorDoPdf.Numero(numero) { EscritoSemPonto = !palavra.Contains((byte)'.') };
    }

    private ValorDoPdf.Nome LerNome()
    {
        ExigirBytes("/"u8);
        ReadOnlySpan<byte> escrito = LerPalavra();
        List<byte> nome = new(escrito.Length);
        while (!escrito.IsEmpty)
        {
            int lidos = escrito[0] == (byte)'#' ? 3 : 1;
            Exigir(lidos <= escrito.Length);
            nome.Add(lidos == 1 ? escrito[0] : Convert.FromHexString(escrito[1..lidos])[0]);
            escrito = escrito[lidos..];
        }

        Exigir(!nome.Contains(0));
        return new ValorDoPdf.Nome(Encoding.Latin1.GetString([.. nome]));
    }

    private ValorDoPdf.Texto LerTextoHexadecimal()
    {
        int inicio = Posicao;
        ExigirBytes("<"u8);
        ReadOnlySpan<byte> algarismos = LerPalavra();
        ExigirBytes(">"u8);
        Exigir(algarismos.Length <= MaiorTextoHexadecimalEmBytes * 2);

        return new ValorDoPdf.Texto(Convert.FromHexString(algarismos)) { PosicaoEmHexadecimal = (inicio, Posicao) };
    }

    private ValorDoPdf.Texto LerTextoEntreParenteses()
    {
        ExigirBytes("("u8);
        List<byte> texto = [];
        int abertos = 1;
        while (abertos > 0)
        {
            abertos += LerCaractereDoTexto(texto);
        }

        // O último caractere lido é o parêntese que fecha o texto.
        return new ValorDoPdf.Texto(texto.SkipLast(1).ToArray());
    }

    /// <summary>Acrescenta ao texto o próximo caractere e devolve quanto muda a quantidade de parênteses abertos.</summary>
    /// <remarks>A quebra de linha depois da barra só parte a escrita; não faz parte do texto.</remarks>
    private int LerCaractereDoTexto(List<byte> texto)
    {
        if (ConsumirQuebraDeLinha())
        {
            texto.Add((byte)'\n');
            return 0;
        }

        if (ConsumirBytes("\\"u8))
        {
            texto.AddRange(ConsumirQuebraDeLinha() ? [] : new[] { LerCaractereEspecial() });
            return 0;
        }

        texto.Add(LerBytes(1).Span[0]);
        return texto[^1] switch { (byte)'(' => 1, (byte)')' => -1, _ => 0 };
    }

    private byte LerCaractereEspecial()
    {
        int especial = "nrtbf()\\"u8.IndexOf(Resto.IsEmpty ? default : Resto[0]);
        if (especial >= 0)
        {
            Posicao++;
            return "\n\r\t\b\f()\\"u8[especial];
        }

        return LerOctal();
    }

    private byte LerOctal()
    {
        int valor = 0;
        int algarismos = 0;
        while (algarismos < 3 && Resto is [>= (byte)'0' and <= (byte)'7', ..])
        {
            valor = (valor * 8) + Resto[0] - '0';
            Posicao++;
            algarismos++;
        }

        Exigir(algarismos > 0 && valor <= byte.MaxValue);
        return (byte)valor;
    }
}
