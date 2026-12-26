namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;

using System.Globalization;
using System.Xml;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using static XmlDoOds;

/// <summary>A parte com a aba: o cabeçalho e as linhas, escritas uma a uma.</summary>
internal static class ConteudoDaPlanilhaOds
{
    internal static void Escrever(XmlWriter xml, PlanilhaDoResultado planilha)
    {
        xml.AbrirParte(Office, "document-content", Table, Text, Style, Fo);
        EstilosDaAbaOds.Escrever(xml, planilha.Colunas);
        xml.Abrir(Office, "body");
        xml.Abrir(Office, "spreadsheet");
        EscreverAba(xml, planilha);
        xml.WriteEndDocument();
    }

    private static void EscreverAba(XmlWriter xml, PlanilhaDoResultado planilha)
    {
        xml.Abrir(Table, "table");
        xml.Atributo(Table, "name", TextoAceito(planilha.NomeDaAba));
        xml.Atributo(Table, "style-name", EstilosDaAbaOds.Aba);
        EscreverColunas(xml, planilha.Colunas.Count);
        EscreverCabecalho(xml, [.. planilha.Colunas.Select(static coluna => coluna.Cabecalho)]);
        foreach (IReadOnlyList<string> linha in planilha.Linhas)
        {
            EscreverLinha(xml, linha);
        }

        xml.WriteEndElement();
    }

    // Declarado na coluna, o estilo da célula vale para todas as células dela sem se repetir em cada uma.
    private static void EscreverColunas(XmlWriter xml, int quantidade)
    {
        for (int posicao = 0; posicao < quantidade; posicao++)
        {
            xml.Abrir(Table, "table-column");
            xml.Atributo(Table, "style-name", EstilosDaAbaOds.Coluna(posicao));
            xml.Atributo(Table, "default-cell-style-name", EstilosDaAbaOds.Celula);
            xml.WriteEndElement();
        }
    }

    // Marcado como cabeçalho, ele se repete em cada página impressa.
    private static void EscreverCabecalho(XmlWriter xml, IReadOnlyList<string> cabecalhos)
    {
        xml.Abrir(Table, "table-header-rows");
        EscreverLinha(xml, cabecalhos);
        xml.WriteEndElement();
    }

    private static void EscreverLinha(XmlWriter xml, IReadOnlyList<string> celulas)
    {
        xml.Abrir(Table, "table-row");
        xml.Atributo(Table, "style-name", EstilosDaAbaOds.Linha);
        foreach (string celula in celulas)
        {
            EscreverCelula(xml, celula);
        }

        xml.WriteEndElement();
    }

    // Toda célula é texto e nenhuma leva fórmula: o que uma pessoa escreveu, como «=1+1», não é calculado por quem abre a planilha.
    private static void EscreverCelula(XmlWriter xml, string texto)
    {
        xml.Abrir(Table, "table-cell");
        xml.Atributo(Office, "value-type", "string");
        xml.Abrir(Text, "p");
        EscreverTexto(xml, TextoAceito(texto));
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    // O formato reduz espaços seguidos a um e descarta os das pontas: os que precisam ficar vão no elemento próprio para eles.
    private static void EscreverTexto(XmlWriter xml, string texto)
    {
        for (int inicio = 0, fim; inicio < texto.Length; inicio = fim)
        {
            fim = FimDoTrecho(texto, inicio);
            if (texto[inicio] == ' ')
            {
                EscreverEspacos(xml, fim - inicio, naPonta: inicio == 0 || fim == texto.Length);
            }
            else
            {
                xml.WriteString(texto[inicio..fim]);
            }
        }
    }

    /// <returns>Onde termina o trecho começado em <paramref name="inicio"/>, feito só de espaços ou só de outros caracteres.</returns>
    private static int FimDoTrecho(string texto, int inicio)
    {
        bool deEspacos = texto[inicio] == ' ';
        int fim = inicio + 1;
        while (fim < texto.Length && texto[fim] == ' ' == deEspacos)
        {
            fim++;
        }

        return fim;
    }

    private static void EscreverEspacos(XmlWriter xml, int quantidade, bool naPonta)
    {
        int comoTexto = naPonta ? 0 : 1;
        xml.WriteString(new string(' ', comoTexto));
        if (quantidade > comoTexto)
        {
            xml.Abrir(Text, "s");
            xml.Atributo(Text, "c", (quantidade - comoTexto).ToString(CultureInfo.InvariantCulture));
            xml.WriteEndElement();
        }
    }
}
