namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using System.Text;

/// <summary>Onde o nome alternativo tem um elemento além dos previstos.</summary>
internal enum LugarDaSobra
{
    Nenhum,
    DepoisDoTexto,
    DepoisDoValor,
    DepoisDosNomes,
}

/// <summary>O nome alternativo de um certificado, com os campos próprios da ICP-Brasil.</summary>
internal sealed class NomeAlternativoBuilder
{
    public const string CampoDaPessoa = "2.16.76.1.3.1";

    /// <summary>Data de nascimento, CPF e os demais números que o certificado traz depois dele: 45 dígitos.</summary>
    public const string DadosDaPessoa = "01011990" + CertificadoBuilder.Cpf + "00000000000" + "000000000000000";

    private static readonly Asn1Tag Etiqueta = new(TagClass.ContextSpecific, 0, isConstructed: true);

    private readonly List<(string Identificador, string Valor, UniversalTagNumber Tipo)> _campos = [];
    private LugarDaSobra _sobra;

    public static X509Extension DaPessoa(string dados = DadosDaPessoa) => new NomeAlternativoBuilder().ComPessoa(dados).Build();

    public NomeAlternativoBuilder ComPessoa(string dados = DadosDaPessoa, UniversalTagNumber tipo = UniversalTagNumber.OctetString) =>
        ComCampo(CampoDaPessoa, dados, tipo);

    public NomeAlternativoBuilder ComCampo(
        string identificador, string valor, UniversalTagNumber tipo = UniversalTagNumber.OctetString)
    {
        _campos.Add((identificador, valor, tipo));

        return this;
    }

    public NomeAlternativoBuilder ComSobra(LugarDaSobra lugar)
    {
        _sobra = lugar;

        return this;
    }

    public X509Extension Build()
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        using (escrita.PushSequence())
        {
            foreach ((string identificador, string valor, UniversalTagNumber tipo) in _campos)
            {
                EscreverCampo(escrita, identificador, valor, tipo);
            }
        }

        EscreverSobra(escrita, LugarDaSobra.DepoisDosNomes);
        return new X509Extension("2.5.29.17", escrita.Encode(), critical: false);
    }

    private void EscreverCampo(AsnWriter escrita, string identificador, string valor, UniversalTagNumber tipo)
    {
        using (escrita.PushSequence(Etiqueta))
        {
            escrita.WriteObjectIdentifier(identificador);
            using (escrita.PushSequence(Etiqueta))
            {
                EscreverValor(escrita, valor, tipo);
                EscreverSobra(escrita, LugarDaSobra.DepoisDoTexto);
            }

            EscreverSobra(escrita, LugarDaSobra.DepoisDoValor);
        }
    }

    private void EscreverSobra(AsnWriter escrita, LugarDaSobra lugar)
    {
        if (_sobra == lugar)
        {
            escrita.WriteNull();
        }
    }

    private static void EscreverValor(AsnWriter escrita, string valor, UniversalTagNumber tipo)
    {
        if (tipo is UniversalTagNumber.OctetString)
        {
            escrita.WriteOctetString(Encoding.ASCII.GetBytes(valor));
        }
        else
        {
            escrita.WriteCharacterString(tipo, valor);
        }
    }
}
