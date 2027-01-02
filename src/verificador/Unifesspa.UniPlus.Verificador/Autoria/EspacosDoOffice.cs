namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;

/// <summary>Os espaços de nomes do Office, cada um no formato de transição, o usual, e no estrito (ISO/IEC 29500).</summary>
internal static class EspacosDoOffice
{
    public static readonly FrozenSet<string> DoWord =
    [
        "http://schemas.openxmlformats.org/wordprocessingml/2006/main",
        "http://purl.oclc.org/ooxml/wordprocessingml/main",
    ];

    public static readonly FrozenSet<string> DoExcel =
    [
        "http://schemas.openxmlformats.org/spreadsheetml/2006/main",
        "http://purl.oclc.org/ooxml/spreadsheetml/main",
    ];

    public static readonly FrozenSet<string> DePropriedadesEstendidas =
    [
        "http://schemas.openxmlformats.org/officeDocument/2006/extended-properties",
        "http://purl.oclc.org/ooxml/officeDocument/extendedProperties",
    ];

    public static readonly FrozenSet<string> DePropriedadesPersonalizadas =
    [
        "http://schemas.openxmlformats.org/officeDocument/2006/custom-properties",
        "http://purl.oclc.org/ooxml/officeDocument/customProperties",
    ];
}
