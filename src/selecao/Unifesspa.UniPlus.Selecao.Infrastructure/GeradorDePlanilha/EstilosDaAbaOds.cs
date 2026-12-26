namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;

using System.Globalization;
using System.Xml;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using static XmlDoOds;

/// <summary>Os estilos que a aba usa: a largura de cada coluna, a quebra de texto, a altura das linhas e a página.</summary>
internal static class EstilosDaAbaOds
{
    internal const string Aba = "aba";
    internal const string Linha = "linha";
    internal const string Celula = "celula";

    internal static string Coluna(int posicao) => string.Create(CultureInfo.InvariantCulture, $"coluna{posicao + 1}");

    internal static void Escrever(XmlWriter xml, IReadOnlyList<ColunaDaPlanilha> colunas)
    {
        xml.Abrir(Office, "automatic-styles");
        for (int posicao = 0; posicao < colunas.Count; posicao++)
        {
            EscreverColuna(xml, Coluna(posicao), colunas[posicao].LarguraEmMilimetros);
        }

        EscreverCelula(xml);
        EscreverLinha(xml);
        EscreverAba(xml);
        xml.WriteEndElement();
    }

    private static void EscreverColuna(XmlWriter xml, string nome, int larguraEmMilimetros)
    {
        AbrirEstilo(xml, nome, "table-column");
        xml.Abrir(Style, "table-column-properties");
        xml.Atributo(Style, "column-width", string.Create(CultureInfo.InvariantCulture, $"{larguraEmMilimetros}mm"));
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void EscreverCelula(XmlWriter xml)
    {
        AbrirEstilo(xml, Celula, "table-cell");
        xml.Abrir(Style, "table-cell-properties");
        xml.Atributo(Fo, "wrap-option", "wrap");
        xml.Atributo(Style, "vertical-align", "top");
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    // A altura acompanha o texto quebrado, para nenhuma linha da célula ficar escondida.
    private static void EscreverLinha(XmlWriter xml)
    {
        AbrirEstilo(xml, Linha, "table-row");
        xml.Abrir(Style, "table-row-properties");
        xml.Atributo(Style, "use-optimal-row-height", "true");
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void EscreverAba(XmlWriter xml)
    {
        AbrirEstilo(xml, Aba, "table");
        xml.Atributo(Style, "master-page-name", PartesFixasDaPlanilhaOds.Pagina);
        xml.WriteEndElement();
    }

    private static void AbrirEstilo(XmlWriter xml, string nome, string familia)
    {
        xml.Abrir(Style, "style");
        xml.Atributo(Style, "name", nome);
        xml.Atributo(Style, "family", familia);
    }
}
