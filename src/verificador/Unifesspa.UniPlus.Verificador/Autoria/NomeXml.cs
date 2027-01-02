namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Xml;

/// <summary>O nome de um elemento ou atributo pelo espaço de nomes: o prefixo varia entre os programas que gravam o arquivo.</summary>
internal readonly record struct NomeXml(string Espaco, string Local)
{
    public static NomeXml De(XmlReader leitor) => new(leitor.NamespaceURI, leitor.LocalName);
}
