namespace Unifesspa.UniPlus.Verificador.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// As cadeias de certificados aceitas nas assinaturas. Só as raízes recebidas aqui dão confiança. Os certificados enviados
/// na assinatura e os do sistema operacional podem completar o caminho, mas nunca o tornam aceito. Nada é baixado da
/// internet.
/// </summary>
/// <remarks>Não consulta se o certificado foi cancelado.</remarks>
public sealed class CertificadosOficiais
{
    private const X509KeyUsageFlags UsosQueAssinamDocumento =
        X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation;

    private static readonly Dictionary<string, HashAlgorithmName> ResumosDasRaizes = new(StringComparer.Ordinal)
    {
        ["1.2.840.113549.1.1.11"] = HashAlgorithmName.SHA256,
        ["1.2.840.113549.1.1.12"] = HashAlgorithmName.SHA384,
        ["1.2.840.113549.1.1.13"] = HashAlgorithmName.SHA512,
        ["1.2.840.10045.4.3.2"] = HashAlgorithmName.SHA256,
        ["1.2.840.10045.4.3.3"] = HashAlgorithmName.SHA384,
        ["1.2.840.10045.4.3.4"] = HashAlgorithmName.SHA512,
    };

    private readonly X509Certificate2[] _raizes;
    private readonly X509Certificate2[] _intermediarias;

    /// <summary>Raiz vencida é admitida aqui: ela recusa os certificados que dependem dela, não a partida do verificador.</summary>
    /// <exception cref="ArgumentException">
    /// Quando não há raiz, alguma não é autoassinada ou foi assinada com algoritmo não previsto aqui.
    /// </exception>
    public CertificadosOficiais(
        IReadOnlyCollection<X509Certificate2> raizes, IReadOnlyCollection<X509Certificate2> intermediarias)
    {
        ArgumentNullException.ThrowIfNull(raizes);
        ArgumentNullException.ThrowIfNull(intermediarias);
        if (raizes.Count == 0)
        {
            throw new ArgumentException("É preciso ao menos uma raiz.", nameof(raizes));
        }

        if (raizes.Select(ProblemaDaRaiz).FirstOrDefault(static problema => problema is not null) is { } problema)
        {
            throw new ArgumentException(problema, nameof(raizes));
        }

        _raizes = [.. raizes];
        _intermediarias = [.. intermediarias];
    }

    /// <summary>
    /// Confere o certificado no instante dado e junta todas as recusas. O certificado que o .NET não consegue processar ao
    /// montar o caminho está fora das cadeias aceitas; qualquer outra exceção é falha do servidor, e sobe.
    /// </summary>
    /// <param name="certificado">O certificado de quem assinou.</param>
    /// <param name="enviadosNaAssinatura">Os demais certificados da assinatura, que só completam o caminho.</param>
    /// <param name="instante">O instante da conferência, nunca a data declarada por quem assinou.</param>
    public ResultadoDoCertificado Conferir(
        X509Certificate2 certificado,
        IReadOnlyCollection<X509Certificate2> enviadosNaAssinatura,
        DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(certificado);
        ArgumentNullException.ThrowIfNull(enviadosNaAssinatura);

        // Nenhuma autoridade oficial emite certificado com extensão ilegível.
        if (!TryLerUso(certificado, out bool assinaDocumento))
        {
            return ResultadoDoCertificado.Recusado([.. RecusasDoCaminho(X509ChainStatusFlags.PartialChain | ProblemaDaValidade(certificado, instante))]);
        }

        SituacaoDoCaminho caminho = MontarCaminho(certificado, PoliticaCom(enviadosNaAssinatura, instante));
        IEnumerable<RecusaDoCertificado> doUso = assinaDocumento ? [] : [RecusaDoCertificado.UsoIncompativelComAssinatura];
        RecusaDoCertificado[] recusas = [.. RecusasDoCaminho(caminho.Problemas | ProblemaDaValidade(certificado, instante)), .. doUso];

        return recusas is [] ? ResultadoDoCertificado.Aceito : ResultadoDoCertificado.Recusado(recusas, caminho.TipoDaExcecao);
    }

    /// <summary>
    /// A validade do próprio certificado, conferida à parte porque o .NET só a informa quando consegue montar o caminho. Vale
    /// do primeiro segundo até o anterior ao do fim, como no .NET. Com data ilegível, não há validade.
    /// </summary>
    private static X509ChainStatusFlags ProblemaDaValidade(X509Certificate2 certificado, DateTimeOffset instante)
    {
        try
        {
            return instante.UtcDateTime >= certificado.NotBefore.ToUniversalTime()
                && instante.UtcDateTime < certificado.NotAfter.ToUniversalTime()
                ? X509ChainStatusFlags.NoError
                : X509ChainStatusFlags.NotTimeValid;
        }
        catch (CryptographicException)
        {
            return X509ChainStatusFlags.NotTimeValid;
        }
    }

    private static IEnumerable<RecusaDoCertificado> RecusasDoCaminho(X509ChainStatusFlags problemas)
    {
        if ((problemas & ~X509ChainStatusFlags.NotTimeValid) != X509ChainStatusFlags.NoError)
        {
            yield return RecusaDoCertificado.ForaDasCadeiasAceitas;
        }

        if (problemas.HasFlag(X509ChainStatusFlags.NotTimeValid))
        {
            yield return RecusaDoCertificado.ForaDaValidade;
        }
    }

    private static bool TryLerUso(X509Certificate2 certificado, out bool assinaDocumento)
    {
        try
        {
            assinaDocumento = AssinaDocumento(certificado.Extensions);
            return true;
        }
        catch (CryptographicException)
        {
            assinaDocumento = false;
            return false;
        }
    }

    /// <summary>As duas extensões são lidas sempre, para que a ilegível apareça mesmo quando a outra já recusa.</summary>
    private static bool AssinaDocumento(X509ExtensionCollection extensoes)
    {
        bool ehDeAutoridade = extensoes.OfType<X509BasicConstraintsExtension>().Any(static e => e.CertificateAuthority);
        bool chaveAssinaDocumento = extensoes.OfType<X509KeyUsageExtension>()
            .All(static e => (e.KeyUsages & UsosQueAssinamDocumento) != X509KeyUsageFlags.None);

        return !ehDeAutoridade && chaveAssinaDocumento;
    }

    private static SituacaoDoCaminho MontarCaminho(X509Certificate2 certificado, X509ChainPolicy politica)
    {
        using X509Chain caminho = new() { ChainPolicy = politica };
        bool completo;
        try
        {
            completo = caminho.Build(certificado);
        }
        catch (CryptographicException ex)
        {
            return new SituacaoDoCaminho(X509ChainStatusFlags.PartialChain, ex.GetType().Name);
        }

        return new SituacaoDoCaminho(ProblemasDoCaminho(caminho, completo));
    }

    private static X509ChainStatusFlags ProblemasDoCaminho(X509Chain caminho, bool completo)
    {
        X509ChainStatusFlags problemas = caminho.ChainStatus
            .Aggregate(X509ChainStatusFlags.NoError, static (juntos, problema) => juntos | problema.Status);
        foreach (X509ChainElement elemento in caminho.ChainElements)
        {
            elemento.Certificate.Dispose();
        }

        // Recusa sem explicação também é recusa.
        return completo || problemas != X509ChainStatusFlags.NoError ? problemas : X509ChainStatusFlags.PartialChain;
    }

    /// <summary>
    /// O caminho montado pelo .NET não confere a assinatura da própria raiz; por isso ela é conferida aqui, com a chave que
    /// a raiz declara. A raiz é citada pela impressão digital, que a identifica sem depender do nome.
    /// </summary>
    private static string? ProblemaDaRaiz(X509Certificate2 raiz)
    {
        AsnReader campos = new AsnReader(raiz.RawDataMemory, AsnEncodingRules.DER).ReadSequence();
        ReadOnlySpan<byte> dadosAssinados = campos.ReadEncodedValue().Span;
        string algoritmo = campos.ReadSequence().ReadObjectIdentifier();
        byte[] assinatura = campos.ReadBitString(out _);
        string impressaoDigital = raiz.GetCertHashString(HashAlgorithmName.SHA256);
        bool emissorEhTitular = raiz.SubjectName.RawData.AsSpan().SequenceEqual(raiz.IssuerName.RawData);
        if (emissorEhTitular && !ResumosDasRaizes.ContainsKey(algoritmo))
        {
            return $"A raiz de impressão digital {impressaoDigital} foi assinada com algoritmo não previsto: {algoritmo}.";
        }

        return emissorEhTitular && AssinadaComAPropriaChave(raiz, dadosAssinados, assinatura, ResumosDasRaizes[algoritmo])
            ? null
            : $"A raiz de impressão digital {impressaoDigital} não é autoassinada.";
    }

    private static bool AssinadaComAPropriaChave(
        X509Certificate2 raiz, ReadOnlySpan<byte> dadosAssinados, byte[] assinatura, HashAlgorithmName resumo)
    {
        using RSA? rsa = raiz.GetRSAPublicKey();
        using ECDsa? curvaEliptica = raiz.GetECDsaPublicKey();

        return rsa?.VerifyData(dadosAssinados, assinatura, resumo, RSASignaturePadding.Pkcs1)
            ?? curvaEliptica?.VerifyData(dadosAssinados, assinatura, resumo, DSASignatureFormat.Rfc3279DerSequence)
            ?? false;
    }

    private X509ChainPolicy PoliticaCom(IEnumerable<X509Certificate2> enviadosNaAssinatura, DateTimeOffset instante)
    {
        X509ChainPolicy politica = new()
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            DisableCertificateDownloads = true,
            RevocationMode = X509RevocationMode.NoCheck,
            VerificationTime = instante.UtcDateTime,
        };
        politica.CustomTrustStore.AddRange(_raizes);
        politica.ExtraStore.AddRange(_intermediarias);
        politica.ExtraStore.AddRange(enviadosNaAssinatura.ToArray());

        return politica;
    }

    private readonly record struct SituacaoDoCaminho(X509ChainStatusFlags Problemas, string? TipoDaExcecao = null);
}
