namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>Onde o ODT e o ODS guardam dados de autoria e o que impede retirá-los.</summary>
public sealed class AutoriaNoOpenDocument : RegravacaoDoPacote
{
    private const string Manifesto = "META-INF/manifest.xml";
    private const string EspacoDoManifesto = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
    private const string PastaDasMiniaturas = "Thumbnails/";

    private static readonly NomeXml ParteDeclarada = new(EspacoDoManifesto, "file-entry");

    private protected override StringComparer Nomes => StringComparer.Ordinal;

    private protected override PlanoDaRetirada Planejar(PacoteDoDocumento pacote)
    {
        Exigir(!pacote.Partes.Any(static parte => EAssinatura(parte.Nome)), Assinado);
        Exigir(!TemParteCifrada(pacote), Protegido);
        Exigir(!pacote.Partes.Any(static parte => EVersaoAnterior(parte.Nome)), ConteudoIncorporado);

        return new PlanoDaRetirada(
            pacote.Partes.Select(static parte => parte.Nome).Where(EMiniatura).ToHashSet(StringComparer.Ordinal),
            static parte => parte.Nome == Manifesto ? new RegraDoManifesto() : EmXml(parte) ? new RegraDoOpenDocument() : null);
    }

    // A norma trata como assinatura toda parte de META-INF com esse trecho no nome.
    private static bool EAssinatura(string parte) =>
        parte.StartsWith("META-INF/", StringComparison.Ordinal) && parte.Contains("signatures", StringComparison.Ordinal);

    private static bool EVersaoAnterior(string parte) =>
        parte == "VersionList.xml" || parte.StartsWith("Versions/", StringComparison.Ordinal);

    private static bool EMiniatura(string parte) =>
        parte.StartsWith(PastaDasMiniaturas, StringComparison.Ordinal) || parte.Contains("/" + PastaDasMiniaturas, StringComparison.Ordinal);

    // O LibreOffice grava partes de configuração com a extensão de XML e sem nenhum conteúdo.
    private static bool EmXml(ParteDoPacote parte) => parte.Tamanho > 0 && (parte.TemExtensao(".xml") || parte.TemExtensao(".rdf"));

    private static bool TemParteCifrada(PacoteDoDocumento pacote)
    {
        using XmlReader manifesto = pacote.LerXml(Manifesto);
        return manifesto.ReadToFollowing("encryption-data", EspacoDoManifesto);
    }

    /// <summary>Retira do manifesto as linhas das miniaturas.</summary>
    private sealed class RegraDoManifesto : RegraDeAutoria
    {
        public override TratamentoDoElemento Tratar(XmlReader elemento) =>
            NomeXml.De(elemento) == ParteDeclarada && EMiniatura(elemento.GetAttribute("full-path", EspacoDoManifesto) ?? string.Empty)
                ? TratamentoDoElemento.Retirar
                : TratamentoDoElemento.Copiar;
    }
}
