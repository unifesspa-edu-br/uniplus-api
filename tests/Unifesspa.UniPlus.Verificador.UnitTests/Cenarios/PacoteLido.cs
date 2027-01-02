namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Autoria;

/// <summary>As partes de um documento já descompactadas, para comparar o antes e o depois da retirada.</summary>
internal sealed class PacoteLido
{
    private readonly Dictionary<string, byte[]> _partes = new(StringComparer.Ordinal);

    private PacoteLido(byte[] arquivo)
    {
        using ZipArchive pacote = new(new MemoryStream(arquivo), ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entrada in pacote.Entries)
        {
            using MemoryStream conteudo = new();
            using Stream origem = entrada.Open();
            origem.CopyTo(conteudo);
            _partes.Add(entrada.FullName, conteudo.ToArray());
        }
    }

    public IReadOnlyCollection<string> Nomes => _partes.Keys;

    public static PacoteLido De(byte[] arquivo) => new(arquivo);

    /// <summary>Retira a autoria, exige que dê certo e lê o resultado.</summary>
    public static PacoteLido SemAutoria(RegravacaoDoPacote formato, byte[] original) => De(Retirar(formato, original));

    public static byte[] Retirar(RegravacaoDoPacote formato, byte[] original)
    {
        using MemoryStream resultado = new();
        formato.Retirar(new MemoryStream(original), resultado, CancellationToken.None).Should().BeNull();

        return resultado.ToArray();
    }

    public static CausaDaAutoriaNaoRetirada? Causa(RegravacaoDoPacote formato, byte[] original) =>
        formato.Retirar(new MemoryStream(original), new MemoryStream(), CancellationToken.None);

    public byte[] Bytes(string parte) => _partes[parte];

    public string Texto(string parte) => Encoding.UTF8.GetString(_partes[parte]);

    public XDocument Xml(string parte) => XDocument.Parse(Texto(parte), LoadOptions.PreserveWhitespace);

    public void NaoDeveTer(params string[] nomes)
    {
        foreach ((string parte, byte[] conteudo) in _partes)
        {
            foreach (string nome in nomes)
            {
                (parte + Encoding.UTF8.GetString(conteudo)).Should().NotContain(nome, "a parte {0} não pode trazer autoria", parte);
            }
        }
    }
}
