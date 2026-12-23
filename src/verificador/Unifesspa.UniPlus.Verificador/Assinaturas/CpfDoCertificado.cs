namespace Unifesspa.UniPlus.Verificador.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Lê do certificado só o CPF da pessoa. O campo da ICP-Brasil em que ele vem traz também data de nascimento e outros
/// documentos, que não são guardados nem expostos.
/// </summary>
public static class CpfDoCertificado
{
    private const string NomeAlternativo = "2.5.29.17";
    private const string DadosDaPessoa = "2.16.76.1.3.1";
    private const int QuantidadeDeDigitos = 45;
    private const int MaiorTamanhoAceito = 64;

    private static readonly Range PosicoesDoCpf = 8..19;
    private static readonly Asn1Tag OutroNome = new(TagClass.ContextSpecific, 0);
    private static readonly Asn1Tag TextoImprimivel = new(UniversalTagNumber.PrintableString);
    private static readonly Asn1Tag TextoUtf8 = new(UniversalTagNumber.UTF8String);

    /// <summary>O CPF, ou nulo quando o campo falta, se repete, tem outro formato, tem elemento a mais ou traz CPF inválido.</summary>
    public static Cpf? Ler(X509Certificate2 certificado)
    {
        ArgumentNullException.ThrowIfNull(certificado);

        try
        {
            string?[] encontrados =
                [.. certificado.Extensions.Where(static e => e.Oid?.Value == NomeAlternativo).SelectMany(CamposDaPessoa)];

            return encontrados is [{ } dados] ? CpfEm(dados) : null;
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    private static IEnumerable<string?> CamposDaPessoa(X509Extension nomeAlternativo)
    {
        foreach (AsnReader outroNome in OutrosNomes(nomeAlternativo))
        {
            if (outroNome.ReadObjectIdentifier() == DadosDaPessoa)
            {
                AsnReader valor = outroNome.ReadSequence(OutroNome);
                outroNome.ThrowIfNotEmpty();
                yield return TextoDe(valor);
            }
        }
    }

    private static IEnumerable<AsnReader> OutrosNomes(X509Extension nomeAlternativo)
    {
        AsnReader extensao = new(nomeAlternativo.RawData, AsnEncodingRules.DER);
        AsnReader nomes = extensao.ReadSequence();
        extensao.ThrowIfNotEmpty();
        while (nomes.HasData)
        {
            if (nomes.PeekTag().HasSameClassAndValue(OutroNome))
            {
                yield return nomes.ReadSequence(OutroNome);
            }
            else
            {
                nomes.ReadEncodedValue();
            }
        }
    }

    private static string? TextoDe(AsnReader valor)
    {
        Asn1Tag tipo = valor.PeekTag();
        string? texto = tipo switch
        {
            _ when tipo == Asn1Tag.PrimitiveOctetString => Encoding.ASCII.GetString(valor.ReadOctetString()),
            _ when tipo == TextoImprimivel => valor.ReadCharacterString(UniversalTagNumber.PrintableString),
            _ when tipo == TextoUtf8 => valor.ReadCharacterString(UniversalTagNumber.UTF8String),
            _ => null,
        };
        valor.ThrowIfNotEmpty();

        return texto;
    }

    /// <summary>
    /// Depois dos dígitos, parte das autoridades acrescenta as letras do órgão que emitiu o documento de identidade; elas
    /// não interessam aqui.
    /// </summary>
    private static Cpf? CpfEm(string dados) =>
        dados.Length is >= QuantidadeDeDigitos and <= MaiorTamanhoAceito && dados.Take(QuantidadeDeDigitos).All(char.IsAsciiDigit)
            ? Cpf.Criar(dados[PosicoesDoCpf]).Value
            : null;
}
