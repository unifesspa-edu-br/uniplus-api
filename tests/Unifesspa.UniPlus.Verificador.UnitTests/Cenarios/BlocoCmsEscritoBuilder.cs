namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// Um bloco CMS escrito campo a campo, para as formas que a biblioteca do .NET lê mas se recusa a gerar. Assina com a chave
/// do certificado; sem chave privada, põe no lugar um byte qualquer.
/// </summary>
internal sealed class BlocoCmsEscritoBuilder(X509Certificate2 certificado)
{
    public const string DadosComuns = "1.2.840.113549.1.7.1";
    public const string DadosAssinados = "1.2.840.113549.1.7.2";

    private static readonly Asn1Tag Etiqueta = new(TagClass.ContextSpecific, 0, isConstructed: true);

    private byte[][] _tiposDoConteudoAssinados = [Identificador(DadosComuns)];
    private byte[][] _certificados = [certificado.RawData];
    private string _tipoDoBloco = DadosComuns;
    private string _resumoDeclarado = BlocoCmsBuilder.Sha256;

    public BlocoCmsEscritoBuilder ComTiposDoConteudoAssinados(params string[] tipos)
    {
        _tiposDoConteudoAssinados = [.. tipos.Select(Identificador)];
        return this;
    }

    public BlocoCmsEscritoBuilder ComTipoDoConteudoMalformado(params byte[] valor)
    {
        _tiposDoConteudoAssinados = [valor];
        return this;
    }

    public BlocoCmsEscritoBuilder ComOutroCertificado(params byte[] codificado)
    {
        _certificados = [certificado.RawData, codificado];
        return this;
    }

    public BlocoCmsEscritoBuilder ComTipoDoBloco(string tipo)
    {
        _tipoDoBloco = tipo;
        return this;
    }

    /// <summary>O resumo calculado continua a ser SHA-256.</summary>
    public BlocoCmsEscritoBuilder ComResumoDeclarado(string identificador)
    {
        _resumoDeclarado = identificador;
        return this;
    }

    public byte[] Build()
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        using (escrita.PushSequence())
        {
            escrita.WriteObjectIdentifier(DadosAssinados);
            using (escrita.PushSequence(Etiqueta))
            using (escrita.PushSequence())
            {
                EscreverDadosAssinados(escrita);
            }
        }

        return escrita.Encode();
    }

    private void EscreverDadosAssinados(AsnWriter escrita)
    {
        EscreverResumoEConteudo(escrita);
        using (escrita.PushSetOf(Etiqueta))
        {
            Array.ForEach(_certificados, codificado => escrita.WriteEncodedValue(codificado));
        }

        using (escrita.PushSetOf())
        using (escrita.PushSequence())
        {
            EscreverAssinante(escrita);
        }
    }

    private void EscreverResumoEConteudo(AsnWriter escrita)
    {
        escrita.WriteInteger(1);
        using (escrita.PushSetOf())
        {
            EscreverIdentificador(escrita, _resumoDeclarado);
        }

        EscreverIdentificador(escrita, _tipoDoBloco);
    }

    private void EscreverAssinante(AsnWriter escrita)
    {
        byte[] atributos = Atributos();
        using RSA? chave = certificado.HasPrivateKey ? certificado.GetRSAPrivateKey() : null;
        escrita.WriteInteger(1);
        using (escrita.PushSequence())
        {
            escrita.WriteEncodedValue(certificado.IssuerName.RawData);
            escrita.WriteInteger(certificado.SerialNumberBytes.Span);
        }

        EscreverIdentificador(escrita, _resumoDeclarado);
        escrita.WriteEncodedValue([0xA0, .. atributos[1..]]);
        EscreverIdentificador(escrita, "1.2.840.113549.1.1.1");
        escrita.WriteOctetString(chave?.SignData(atributos, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1) ?? [0x01]);
    }

    /// <summary>Assina-se o conjunto com a etiqueta comum; no bloco, o mesmo conjunto leva a etiqueta do campo.</summary>
    private byte[] Atributos()
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        using (escrita.PushSetOf())
        {
            foreach (byte[] tipo in _tiposDoConteudoAssinados)
            {
                EscreverAtributo(escrita, "1.2.840.113549.1.9.3", valor => valor.WriteEncodedValue(tipo));
            }

            EscreverAtributo(
                escrita, "1.2.840.113549.1.9.4", static valor => valor.WriteOctetString(SHA256.HashData(BlocoCmsBuilder.Conteudo)));
        }

        return escrita.Encode();
    }

    private static void EscreverAtributo(AsnWriter escrita, string identificador, Action<AsnWriter> escreverValor)
    {
        using (escrita.PushSequence())
        {
            escrita.WriteObjectIdentifier(identificador);
            using (escrita.PushSetOf())
            {
                escreverValor(escrita);
            }
        }
    }

    private static byte[] Identificador(string identificador)
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        escrita.WriteObjectIdentifier(identificador);

        return escrita.Encode();
    }

    private static void EscreverIdentificador(AsnWriter escrita, string identificador)
    {
        using (escrita.PushSequence())
        {
            escrita.WriteObjectIdentifier(identificador);
        }
    }
}
