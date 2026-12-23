namespace Unifesspa.UniPlus.Verificador.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// Uma assinatura digital íntegra de um PDF: o bloco CMS corresponde ao conteúdo que cobre e ao certificado que traz.
/// Não diz se o certificado é aceito nem de quem ele é; isso cabe a <see cref="CertificadosOficiais"/> e a
/// <see cref="CpfDoCertificado"/>.
/// </summary>
/// <remarks>É classe, e não record, para que o texto dela nunca traga o nome nem o CPF que estão no certificado.</remarks>
public sealed class AssinaturaDigital
{
    private const string Sha256 = "2.16.840.1.101.3.4.2.1";
    private const string DadosComuns = "1.2.840.113549.1.7.1";
    private const string TipoDoConteudo = "1.2.840.113549.1.9.3";
    private const string IdentificacaoDoCertificado = "1.2.840.113549.1.9.16.2.47";
    private const int MaiorQuantidadeDeCertificados = 10;
    private const int MenorChaveRsaEmBits = 2048;
    private const int MenorCurvaElipticaEmBits = 256;

    private static readonly Dictionary<string, HashAlgorithmName> ResumosAceitos = new(StringComparer.Ordinal)
    {
        [Sha256] = HashAlgorithmName.SHA256,
        ["2.16.840.1.101.3.4.2.2"] = HashAlgorithmName.SHA384,
        ["2.16.840.1.101.3.4.2.3"] = HashAlgorithmName.SHA512,
    };

    private AssinaturaDigital(X509Certificate2 certificadoDeQuemAssinou, IEnumerable<X509Certificate2> certificados)
    {
        CertificadoDeQuemAssinou = certificadoDeQuemAssinou;
        DemaisCertificados =
            [.. certificados.Where(c => !c.RawDataMemory.Span.SequenceEqual(certificadoDeQuemAssinou.RawDataMemory.Span))];
    }

    public X509Certificate2 CertificadoDeQuemAssinou { get; }

    /// <summary>Os outros certificados do bloco. Só completam o caminho até uma raiz oficial; nunca dão confiança.</summary>
    public IReadOnlyList<X509Certificate2> DemaisCertificados { get; }

    /// <summary>Confere o bloco e junta todos os defeitos; só deixa de fazer a conferência que depende de dado ausente.</summary>
    /// <param name="espacoDaAssinatura">Os bytes do espaço <c>/Contents</c>: o bloco CMS e a sobra depois dele.</param>
    /// <param name="conteudoCoberto">Os bytes do PDF que a assinatura cobre.</param>
    public static ResultadoDaAssinaturaDigital Conferir(ReadOnlyMemory<byte> espacoDaAssinatura, byte[] conteudoCoberto)
    {
        ArgumentNullException.ThrowIfNull(conteudoCoberto);

        try
        {
            return ConferirBloco(espacoDaAssinatura, conteudoCoberto);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            return ResultadoDaAssinaturaDigital.NaoIntegra([DefeitoDaAssinatura.BlocoIlegivel], ex.GetType().Name);
        }
    }

    private static ResultadoDaAssinaturaDigital ConferirBloco(ReadOnlyMemory<byte> espaco, byte[] conteudoCoberto)
    {
        AsnDecoder.ReadEncodedValue(espaco.Span, AsnEncodingRules.BER, out _, out _, out int tamanhoDoBloco);
        SignedCms bloco = new(new ContentInfo(conteudoCoberto), detached: true);
        bloco.Decode(espaco.Span[..tamanhoDoBloco]);
        X509Certificate2Collection certificados = bloco.Certificates;
        if (certificados.Count > MaiorQuantidadeDeCertificados)
        {
            return ResultadoDaAssinaturaDigital.NaoIntegra([DefeitoDaAssinatura.CertificadosDemais]);
        }

        ConteudoDeclarado conteudo = LerConteudoDeclarado(espaco[..tamanhoDoBloco]);

        return Resultado(DefeitosDoEspaco(espaco.Span[tamanhoDoBloco..], conteudo), bloco.SignerInfos, conteudo.Tipo, certificados);
    }

    private static ResultadoDaAssinaturaDigital Resultado(
        IEnumerable<DefeitoEncontrado> defeitosDoEspaco,
        SignerInfoCollection assinantes,
        string tipoDoConteudo,
        X509Certificate2Collection certificados)
    {
        DefeitoEncontrado[] defeitos = [.. defeitosDoEspaco, .. DefeitosDosAssinantes(assinantes, tipoDoConteudo)];

        return defeitos is [] && assinantes is [{ Certificate: { } certificado }]
            ? ResultadoDaAssinaturaDigital.Integra(new AssinaturaDigital(certificado, certificados))
            : ResultadoDaAssinaturaDigital.NaoIntegra(
                [.. defeitos.Select(static defeito => defeito.Defeito)],
                defeitos.Select(static defeito => defeito.TipoDaExcecao).FirstOrDefault(static tipo => tipo is not null));
    }

    private static List<DefeitoEncontrado> DefeitosDoEspaco(ReadOnlySpan<byte> sobra, ConteudoDeclarado conteudo)
    {
        List<DefeitoEncontrado> defeitos = [];
        if (sobra.ContainsAnyExcept((byte)0))
        {
            defeitos.Add(new DefeitoEncontrado(DefeitoDaAssinatura.SobraDiferenteDeZeros));
        }

        if (conteudo.EstaEmbutido)
        {
            defeitos.Add(new DefeitoEncontrado(DefeitoDaAssinatura.ConteudoEmbutido));
        }

        return defeitos;
    }

    /// <summary>
    /// Lê o bloco até o lugar do conteúdo, porque o <see cref="SignedCms"/> aberto com conteúdo destacado não informa o tipo
    /// declarado nem que há conteúdo embutido.
    /// </summary>
    private static ConteudoDeclarado LerConteudoDeclarado(ReadOnlyMemory<byte> bloco)
    {
        AsnReader dadosAssinados = new AsnReader(bloco, AsnEncodingRules.BER).ReadSequence();
        dadosAssinados.ReadObjectIdentifier();
        dadosAssinados = dadosAssinados.ReadSequence(new Asn1Tag(TagClass.ContextSpecific, 0)).ReadSequence();
        dadosAssinados.ReadInteger();
        dadosAssinados.ReadEncodedValue();
        AsnReader conteudo = dadosAssinados.ReadSequence();
        string tipo = conteudo.ReadObjectIdentifier();

        return new ConteudoDeclarado(tipo, conteudo.HasData);
    }

    private static IEnumerable<DefeitoEncontrado> DefeitosDosAssinantes(SignerInfoCollection assinantes, string tipoDoConteudo)
    {
        if (assinantes is not [SignerInfo assinante])
        {
            return [new DefeitoEncontrado(DefeitoDaAssinatura.QuantidadeDeAssinantesDiferenteDeUm)];
        }

        IEnumerable<DefeitoEncontrado> daForma = DefeitosDaForma(assinante, tipoDoConteudo);

        return assinante.Certificate is { } certificado
            ? daForma.Concat(DefeitosPeloCertificado(assinante, certificado))
            : daForma.Append(new DefeitoEncontrado(DefeitoDaAssinatura.CertificadoDeQuemAssinouAusente));
    }

    private static IEnumerable<DefeitoEncontrado> DefeitosDaForma(SignerInfo assinante, string tipoDoConteudo)
    {
        if (assinante.CounterSignerInfos.Count > 0)
        {
            yield return new DefeitoEncontrado(DefeitoDaAssinatura.ContraAssinaturaPresente);
        }

        if (DefeitoDosAtributos(assinante, tipoDoConteudo) is { } dosAtributos)
        {
            yield return dosAtributos;
        }

        if (!ResumosAceitos.ContainsKey(assinante.DigestAlgorithm.Value ?? string.Empty))
        {
            yield return new DefeitoEncontrado(DefeitoDaAssinatura.ResumoNaoAceito);
        }
    }

    private static DefeitoEncontrado? DefeitoDosAtributos(SignerInfo assinante, string tipoDoConteudo)
    {
        if (assinante.SignedAttributes.Count == 0)
        {
            return new DefeitoEncontrado(DefeitoDaAssinatura.AtributosAssinadosAusentes);
        }

        AsnEncodedData[] tiposAssinados =
            [.. AtributosAssinados(assinante, TipoDoConteudo).SelectMany(static atributo => atributo.Values.Cast<AsnEncodedData>())];

        return tipoDoConteudo == DadosComuns && tiposAssinados is [Pkcs9ContentType { ContentType.Value: DadosComuns }]
            ? null
            : new DefeitoEncontrado(DefeitoDaAssinatura.TipoDoConteudoInvalido);
    }

    private static IEnumerable<DefeitoEncontrado> DefeitosPeloCertificado(SignerInfo assinante, X509Certificate2 certificado)
    {
        DefeitoEncontrado? daChave = DefeitoDaChave(certificado);
        DefeitoEncontrado? doAtributo = AtributosIdentificam(assinante, certificado)
            ? null
            : new DefeitoEncontrado(DefeitoDaAssinatura.AtributoIdentificaOutroCertificado);
        DefeitoEncontrado? daCorrespondencia = daChave is null ? DefeitoDaCorrespondencia(assinante) : null;

        return new[] { daChave, doAtributo, daCorrespondencia }.OfType<DefeitoEncontrado>();
    }

    private static DefeitoEncontrado? DefeitoDaChave(X509Certificate2 certificado)
    {
        try
        {
            return ChaveAceita(certificado) ? null : new DefeitoEncontrado(DefeitoDaAssinatura.ChaveNaoAceita);
        }
        catch (Exception ex) when (ex is CryptographicException or NotSupportedException)
        {
            return new DefeitoEncontrado(DefeitoDaAssinatura.ChaveNaoAceita, ex.GetType().Name);
        }
    }

    private static bool ChaveAceita(X509Certificate2 certificado)
    {
        using RSA? rsa = certificado.GetRSAPublicKey();
        using ECDsa? curvaEliptica = certificado.GetECDsaPublicKey();

        return rsa?.KeySize >= MenorChaveRsaEmBits || curvaEliptica?.KeySize >= MenorCurvaElipticaEmBits;
    }

    /// <summary>O atributo é facultativo. Quando existe, traz um só valor, e ele aponta para o certificado.</summary>
    private static bool AtributosIdentificam(SignerInfo assinante, X509Certificate2 certificado) =>
        AtributosAssinados(assinante, IdentificacaoDoCertificado)
            .All(atributo => atributo.Values.Count == 1 && Identifica(atributo.Values[0].RawData, certificado));

    /// <summary>O primeiro certificado da lista é o de quem assinou; sem algoritmo declarado, o resumo é SHA-256 (RFC 5035).</summary>
    private static bool Identifica(byte[] valorDoAtributo, X509Certificate2 certificado)
    {
        AsnReader primeiro = new AsnReader(valorDoAtributo, AsnEncodingRules.BER).ReadSequence().ReadSequence().ReadSequence();
        string algoritmo = primeiro.PeekTag().HasSameClassAndValue(Asn1Tag.Sequence)
            ? primeiro.ReadSequence().ReadObjectIdentifier()
            : Sha256;

        return ResumosAceitos.TryGetValue(algoritmo, out HashAlgorithmName resumo)
            && primeiro.ReadOctetString().AsSpan().SequenceEqual(certificado.GetCertHash(resumo));
    }

    private static IEnumerable<CryptographicAttributeObject> AtributosAssinados(SignerInfo assinante, string identificador) =>
        assinante.SignedAttributes.Cast<CryptographicAttributeObject>().Where(atributo => atributo.Oid.Value == identificador);

    /// <summary>Qualquer exceção inesperada da biblioteca também é recusa: a assinatura não foi confirmada.</summary>
    private static DefeitoEncontrado? DefeitoDaCorrespondencia(SignerInfo assinante)
    {
        try
        {
            assinante.CheckSignature(verifySignatureOnly: true);
            return null;
        }
        catch (CryptographicException)
        {
            return new DefeitoEncontrado(DefeitoDaAssinatura.AssinaturaNaoCorresponde);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        {
            return new DefeitoEncontrado(DefeitoDaAssinatura.AssinaturaNaoCorresponde, ex.GetType().Name);
        }
    }

    private sealed record DefeitoEncontrado(DefeitoDaAssinatura Defeito, string? TipoDaExcecao = null);

    private readonly record struct ConteudoDeclarado(string Tipo, bool EstaEmbutido);
}
