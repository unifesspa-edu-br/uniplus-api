namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <param name="Crc32Declarado">
/// O resumo que o próprio pacote declara. Comparado depois da regravação, mostra que o conteúdo lido é o que foi gravado.
/// </param>
internal sealed record ParteDoPacote(string Nome, long Tamanho, string Sha256, uint Crc32Declarado)
{
    public bool TemExtensao(string extensao) => Nome.EndsWith(extensao, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// As partes de um documento gravado como pacote compactado (DOCX, XLSX, ODT, ODS). Nada é extraído para o disco, e toda
/// parte é lida uma vez ao abrir, para contar os bytes que ela tem de fato: o tamanho declarado pode mentir.
/// </summary>
internal sealed class PacoteDoDocumento : IDisposable
{
    public const int MaiorQuantidadeDePartes = 5_000;
    public const long MaiorTamanhoTotalEmBytes = 100L * 1024 * 1024;

    /// <summary>O limite de tamanho de cada parte que se lê como XML.</summary>
    public const long MaiorXmlEmBytes = 8L * 1024 * 1024;

    private const int BytesPorBloco = 81920;

    // Aparece no lugar do que não é UTF-8: gravado de volta, o nome seria outro.
    private const char CaractereIlegivel = '\uFFFD';

    private static readonly XmlReaderSettings LeituraSemBuscaExterna =
        new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true };

    private readonly ZipArchive _zip;
    private readonly Dictionary<string, (ZipArchiveEntry Entrada, long Tamanho)> _entradas;
    private readonly List<ParteDoPacote> _partes = [];
    private long _bytesLidos;

    private PacoteDoDocumento(ZipArchive zip, StringComparer nomes, CancellationToken cancelamento)
    {
        _zip = zip;
        _entradas = new Dictionary<string, (ZipArchiveEntry, long)>(nomes);
        Cancelamento = cancelamento;
    }

    /// <summary>As partes, na ordem do pacote.</summary>
    public IReadOnlyList<ParteDoPacote> Partes => _partes;

    /// <summary>O pedido de parar de quem abriu o pacote, que vale para tudo que se faz com ele.</summary>
    public CancellationToken Cancelamento { get; }

    /// <param name="arquivo">O pacote inteiro, que aceita mudar de posição. Continua aberto depois.</param>
    /// <param name="nomes">Quando dois nomes de parte são o mesmo, conforme o formato.</param>
    /// <exception cref="AutoriaNaoRetiradaException">Nome inseguro ou repetido, parte cifrada ou limite excedido.</exception>
    /// <exception cref="InvalidDataException">O arquivo não é um pacote legível.</exception>
    public static PacoteDoDocumento Abrir(Stream arquivo, StringComparer nomes, CancellationToken cancellationToken)
    {
        arquivo.Position = 0;
        PacoteDoDocumento pacote = new(new ZipArchive(arquivo, ZipArchiveMode.Read, leaveOpen: true), nomes, cancellationToken);
        try
        {
            pacote.LerPartes();
            return pacote;
        }
        catch
        {
            pacote.Dispose();
            throw;
        }
    }

    public Stream Abrir(string nome) => _entradas[nome].Entrada.Open();

    /// <exception cref="AutoriaNaoRetiradaException">Quando o pacote não tem a parte ou ela passa do limite.</exception>
    public XmlReader LerXml(string nome)
    {
        Exigir(_entradas.TryGetValue(nome, out (ZipArchiveEntry Entrada, long Tamanho) parte), EstruturaInvalida);
        Exigir(parte.Tamanho <= MaiorXmlEmBytes, LimiteExcedido);
        return XmlReader.Create(Abrir(nome), LeituraSemBuscaExterna);
    }

    public NomeXml RaizDe(string nome)
    {
        using XmlReader leitor = LerXml(nome);
        leitor.MoveToContent();

        return NomeXml.De(leitor);
    }

    public void Dispose() => _zip.Dispose();

    private static bool NomeAceito(string nome) =>
        nome is not ([] or ['/', ..] or [_, ':', ..])
        && !nome.Contains('\\', StringComparison.Ordinal)
        && !nome.Contains(CaractereIlegivel, StringComparison.Ordinal)
        && !nome.Split('/').Contains("..", StringComparer.Ordinal);

    private void LerPartes()
    {
        Exigir(_zip.Entries.Count <= MaiorQuantidadeDePartes, LimiteExcedido);
        byte[] bloco = new byte[BytesPorBloco];
        foreach (ZipArchiveEntry entrada in _zip.Entries)
        {
            Exigir(NomeAceito(entrada.FullName) && !_entradas.ContainsKey(entrada.FullName), EstruturaInvalida);
            Exigir(!entrada.IsEncrypted, Protegido);
            ParteDoPacote parte = LerParte(entrada, bloco);
            _partes.Add(parte);
            _entradas.Add(parte.Nome, (entrada, parte.Tamanho));
        }
    }

    private ParteDoPacote LerParte(ZipArchiveEntry entrada, byte[] bloco)
    {
        long lidosAntes = _bytesLidos;
        using IncrementalHash resumo = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using Stream conteudo = entrada.Open();
        int lidos;
        while ((lidos = conteudo.Read(bloco)) > 0)
        {
            Cancelamento.ThrowIfCancellationRequested();
            _bytesLidos += lidos;
            Exigir(_bytesLidos <= MaiorTamanhoTotalEmBytes, LimiteExcedido);
            resumo.AppendData(bloco, 0, lidos);
        }

        return new ParteDoPacote(entrada.FullName, _bytesLidos - lidosAntes, Convert.ToHexStringLower(resumo.GetHashAndReset()), entrada.Crc32);
    }
}
