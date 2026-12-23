namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// Uma autoridade certificadora gerada no próprio teste, com raiz e duas intermediárias, uma abaixo da outra. Duas
/// instâncias têm os mesmos nomes e chaves diferentes.
/// </summary>
public sealed class AutoridadeCertificadoraDeTeste : IDisposable
{
    public static readonly DateTimeOffset Instante = new(2026, 12, 23, 15, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset InicioPadrao = Instante.AddYears(-5);
    private static readonly DateTimeOffset FimPadrao = Instante.AddYears(10);

    public AutoridadeCertificadoraDeTeste()
    {
        using RSA chaveDaRaiz = RSA.Create(2048);
        using RSA chaveDaIntermediaria = RSA.Create(2048);
        using RSA chaveDaSegunda = RSA.Create(2048);
        Raiz = Emitir("Autoridade Raiz de Teste", chaveDaRaiz, emissor: null, InicioPadrao, FimPadrao);
        Intermediaria = Emitir("Autoridade Intermediária de Teste", chaveDaIntermediaria, Raiz, InicioPadrao, FimPadrao);
        SegundaIntermediaria = Emitir("Segunda Autoridade Intermediária de Teste", chaveDaSegunda, Intermediaria, InicioPadrao, FimPadrao);
    }

    public X509Certificate2 Raiz { get; }

    public X509Certificate2 Intermediaria { get; }

    public X509Certificate2 SegundaIntermediaria { get; }

    internal CertificadoBuilder CertificadoDePessoa() => new CertificadoBuilder().EmitidoPor(Intermediaria);

    /// <summary>A mesma raiz, com o mesmo nome e a mesma chave, vencida um dia antes do instante dos testes.</summary>
    internal X509Certificate2 RaizVencida() => Reemitir(Raiz, emissor: null, Instante.AddDays(-1));

    /// <summary>A mesma intermediária, com o mesmo nome e a mesma chave, vencida um dia antes do instante dos testes.</summary>
    internal X509Certificate2 IntermediariaVencida() => Reemitir(Intermediaria, Raiz, Instante.AddDays(-1));

    internal static X509Certificate2 RaizDeCurvaEliptica()
    {
        using ECDsa chave = ECDsa.Create(ECCurve.NamedCurves.nistP384);

        return new CertificateRequest("CN=Autoridade Raiz de Teste", chave, HashAlgorithmName.SHA384)
            .CreateSelfSigned(InicioPadrao, FimPadrao);
    }

    internal static X509Certificate2 RaizRsa(HashAlgorithmName resumo, RSASignaturePadding preenchimento)
    {
        using RSA chave = RSA.Create(2048);

        return new CertificateRequest("CN=Autoridade Raiz de Teste", chave, resumo, preenchimento)
            .CreateSelfSigned(InicioPadrao, FimPadrao);
    }

    /// <summary>Assinada com a própria chave, mas em nome de outro emissor.</summary>
    internal X509Certificate2 RaizComOutroEmissor()
    {
        using RSA chave = Raiz.GetRSAPrivateKey()!;
        CertificateRequest pedido = new(Raiz.SubjectName, chave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        return Assinar(chave, Intermediaria.SubjectName, pedido, InicioPadrao, FimPadrao);
    }

    internal static X509Certificate2 Assinar(
        X509Certificate2 emissor, CertificateRequest pedido, DateTimeOffset inicio, DateTimeOffset fim)
    {
        using RSA chave = emissor.GetRSAPrivateKey()!;

        return Assinar(chave, emissor.SubjectName, pedido, inicio, fim);
    }

    private static X509Certificate2 Assinar(
        RSA chave, X500DistinguishedName emissor, CertificateRequest pedido, DateTimeOffset inicio, DateTimeOffset fim)
    {
        X509SignatureGenerator gerador = X509SignatureGenerator.CreateForRSA(chave, RSASignaturePadding.Pkcs1);
        byte[] numeroDeSerie = [0x01, .. RandomNumberGenerator.GetBytes(15)];

        return pedido.Create(emissor, gerador, inicio, fim, numeroDeSerie);
    }

    public void Dispose()
    {
        Raiz.Dispose();
        Intermediaria.Dispose();
        SegundaIntermediaria.Dispose();
    }

    private static X509Certificate2 Reemitir(X509Certificate2 original, X509Certificate2? emissor, DateTimeOffset fim)
    {
        using RSA chave = original.GetRSAPrivateKey()!;

        return Emitir(original.GetNameInfo(X509NameType.SimpleName, forIssuer: false), chave, emissor, InicioPadrao, fim);
    }

    private static X509Certificate2 Emitir(
        string nome, RSA chave, X509Certificate2? emissor, DateTimeOffset inicio, DateTimeOffset fim)
    {
        CertificateRequest pedido = new($"CN={nome}, O=Teste, C=BR", chave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        pedido.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, critical: true));
        pedido.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, critical: true));
        if (emissor is null)
        {
            return pedido.CreateSelfSigned(inicio, fim);
        }

        using X509Certificate2 publico = Assinar(emissor, pedido, inicio, fim);

        return publico.CopyWithPrivateKey(chave);
    }
}
