namespace Unifesspa.UniPlus.Verificador.Autoria;

/// <summary>Os dados que a biblioteca do SharePoint grava em <c>customXml</c>, com os nomes de quem tem ligação com o arquivo.</summary>
internal static class PropriedadesDoSharePoint
{
    private static readonly string[] InicioDosEspacos =
    [
        "http://schemas.microsoft.com/office/2006/metadata/",
        "http://schemas.microsoft.com/sharepoint/",
    ];

    public static bool Serve(NomeXml raiz) => InicioDosEspacos.Any(inicio => raiz.Espaco.StartsWith(inicio, StringComparison.OrdinalIgnoreCase));

    /// <param name="prefixos">As declarações de prefixo de um controle de conteúdo ligado a uma parte do pacote.</param>
    public static bool Cita(string prefixos) => InicioDosEspacos.Any(inicio => prefixos.Contains(inicio, StringComparison.OrdinalIgnoreCase));
}
