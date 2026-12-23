namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// O certificado de uma pessoa fictícia do portal. Sem outra indicação, tem a forma medida num certificado do gov.br: RSA
/// de 2048 bits, uso de chave só de assinatura digital, autenticação de cliente e proteção de e-mail, e o CPF no nome
/// alternativo.
/// </summary>
internal sealed class CertificadoBuilder
{
    public const string Nome = "Betina Marina Valentina das Neves";
    public const string Cpf = "36575606458";

    private const string RestricoesBasicas = "2.5.29.19";
    private const string UsoDaChave = "2.5.29.15";
    private const string UsoEstendido = "2.5.29.37";
    private const string NomeAlternativo = "2.5.29.17";

    private readonly Dictionary<string, X509Extension> _extensoes = new(StringComparer.Ordinal)
    {
        [RestricoesBasicas] = new X509BasicConstraintsExtension(false, false, 0, critical: true),
        [UsoDaChave] = new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true),
        [UsoEstendido] = UsosEstendidos("1.3.6.1.5.5.7.3.2", "1.3.6.1.5.5.7.3.4"),
        [NomeAlternativo] = NomeAlternativoBuilder.DaPessoa(),
    };

    private Func<AsymmetricAlgorithm> _gerarChave = static () => RSA.Create(2048);
    private PublicKey? _soChavePublica;
    private X509Certificate2? _emissor;
    private DateTimeOffset _inicio = AutoridadeCertificadoraDeTeste.Instante.AddDays(-1);
    private DateTimeOffset _fim = AutoridadeCertificadoraDeTeste.Instante.AddYears(1);

    public CertificadoBuilder EmitidoPor(X509Certificate2 emissor)
    {
        _emissor = emissor;
        return this;
    }

    public CertificadoBuilder Autoassinado()
    {
        _emissor = null;
        return this;
    }

    public CertificadoBuilder ComChave(Func<AsymmetricAlgorithm> gerarChave)
    {
        _gerarChave = gerarChave;
        return this;
    }

    /// <summary>Para chave que o .NET não usa em certificado: o certificado sai sem a chave privada.</summary>
    public CertificadoBuilder ComSoAChavePublica(PublicKey chave)
    {
        _soChavePublica = chave;
        return this;
    }

    public CertificadoBuilder ValidoEntre(DateTimeOffset inicio, DateTimeOffset fim)
    {
        (_inicio, _fim) = (inicio, fim);
        return this;
    }

    public CertificadoBuilder ValidoAte(DateTimeOffset fim) => ValidoEntre(_inicio, fim);

    public CertificadoBuilder DeAutoridade() =>
        Com(RestricoesBasicas, new X509BasicConstraintsExtension(true, false, 0, critical: true));

    public CertificadoBuilder SemRestricoesBasicas() => Sem(RestricoesBasicas);

    public CertificadoBuilder ComRestricoesBasicasIlegiveis() =>
        Com(RestricoesBasicas, new X509Extension(RestricoesBasicas, [0xFF], critical: true));

    public CertificadoBuilder ComUsoDaChave(X509KeyUsageFlags uso) =>
        Com(UsoDaChave, new X509KeyUsageExtension(uso, critical: true));

    public CertificadoBuilder SemUsoDaChave() => Sem(UsoDaChave);

    public CertificadoBuilder ComUsoDaChaveIlegivel() =>
        Com(UsoDaChave, new X509Extension(UsoDaChave, [0xFF], critical: true));

    public CertificadoBuilder ComUsoEstendido(string uso) => Com(UsoEstendido, UsosEstendidos(uso));

    public CertificadoBuilder ComNomeAlternativo(X509Extension nomeAlternativo) => Com(NomeAlternativo, nomeAlternativo);

    public CertificadoBuilder SemNomeAlternativo() => Sem(NomeAlternativo);

    /// <summary>A extensão de certificado delegado (RFC 3820), com o conteúdo bem formado.</summary>
    public CertificadoBuilder ComDelegacao() => Com("1.3.6.1.5.5.7.1.14", new X509Extension(
        "1.3.6.1.5.5.7.1.14",
        [0x30, 0x0C, 0x30, 0x0A, 0x06, 0x08, 0x2B, 0x06, 0x01, 0x05, 0x05, 0x07, 0x15, 0x01],
        critical: true));

    public CertificadoBuilder ComEnderecoDoEmissor(string endereco) =>
        Com("1.3.6.1.5.5.7.1.1", new X509AuthorityInformationAccessExtension([], [endereco]));

    public CertificadoBuilder ComExtensao(string identificador, byte[] valor) =>
        Com(identificador, new X509Extension(identificador, valor, critical: false));

    public X509Certificate2 Build()
    {
        if (_soChavePublica is not null)
        {
            return AutoridadeCertificadoraDeTeste.Assinar(EmissorObrigatorio, Pedido(_soChavePublica), _inicio, _fim);
        }

        using AsymmetricAlgorithm chave = _gerarChave();
        if (_emissor is null)
        {
            return PedidoAutoassinado(chave).CreateSelfSigned(_inicio, _fim);
        }

        using X509Certificate2 publico = AutoridadeCertificadoraDeTeste.Assinar(_emissor, Pedido(new PublicKey(chave)), _inicio, _fim);

        return chave is RSA rsa ? publico.CopyWithPrivateKey(rsa) : publico.CopyWithPrivateKey((ECDsa)chave);
    }

    private X509Certificate2 EmissorObrigatorio => _emissor ?? throw new InvalidOperationException("Falta o emissor do certificado.");

    private static X500DistinguishedName Titular => new($"CN={Nome}:{Cpf}, O=Teste, C=BR");

    private static X509EnhancedKeyUsageExtension UsosEstendidos(params string[] usos)
    {
        OidCollection identificadores = [];
        foreach (string uso in usos)
        {
            identificadores.Add(new Oid(uso));
        }

        return new X509EnhancedKeyUsageExtension(identificadores, critical: false);
    }

    private CertificadoBuilder Com(string identificador, X509Extension extensao)
    {
        _extensoes[identificador] = extensao;
        return this;
    }

    private CertificadoBuilder Sem(string identificador)
    {
        _extensoes.Remove(identificador);
        return this;
    }

    private CertificateRequest Pedido(PublicKey chave) => ComExtensoes(new CertificateRequest(Titular, chave, HashAlgorithmName.SHA256));

    private CertificateRequest PedidoAutoassinado(AsymmetricAlgorithm chave) => ComExtensoes(
        new CertificateRequest(Titular, (RSA)chave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

    private CertificateRequest ComExtensoes(CertificateRequest pedido)
    {
        foreach (X509Extension extensao in _extensoes.Values)
        {
            pedido.CertificateExtensions.Add(extensao);
        }

        return pedido;
    }
}
