namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// A margem de baixo da página, que precisa caber o rodapé inteiro: o que passar dela fica por cima do texto do documento. O serviço que
/// gera o PDF não mede o rodapé, por isso a quantidade de linhas dos nomes é calculada aqui, sempre para mais.
/// </summary>
internal static class MargemDoRodape
{
    // Com uma linha só. Cada linha a mais tem 12 pontos, arredondados para cima.
    private const decimal CentimetrosComUmaLinha = 2m;
    private const decimal CentimetrosPorLinhaAMais = 0.43m;

    // Quantas letras largas de 9 pontos cabem entre as margens da folha A4 em cada posição. Um texto comum tem letras mais estreitas.
    private const int LetrasPorLinhaEmPe = 74;
    private const int LetrasPorLinhaDeitada = 110;

    // O local e a data ocupam uma linha, e o número da página, outra.
    private const int LinhasSemOsNomes = 2;

    internal static string Da(DocumentoComTabelas documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        int letrasPorLinha = documento.Orientacao == OrientacaoDaPagina.Deitada ? LetrasPorLinhaDeitada : LetrasPorLinhaEmPe;
        int linhas = LinhasSemOsNomes + LinhasDe(PaginaHtmlDoDocumento.NomesEmUmaLinha(documento.Assinantes), letrasPorLinha);
        return string.Create(CultureInfo.InvariantCulture, $"{CentimetrosComUmaLinha + ((linhas - 1) * CentimetrosPorLinhaAMais):0.##}cm");
    }

    private static int LinhasDe(string texto, int letrasPorLinha)
    {
        (int linhas, int ocupadas) = (1, 0);

        foreach (string palavra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            (linhas, ocupadas) = ComAPalavra(palavra.Length, linhas, ocupadas, letrasPorLinha);
        }

        return linhas;
    }

    // Quebra entre palavras, como o navegador. Só a palavra maior que uma linha inteira continua na linha seguinte.
    private static (int Linhas, int Ocupadas) ComAPalavra(int letras, int linhas, int ocupadas, int letrasPorLinha)
    {
        if (ocupadas > 0 && ocupadas + 1 + letras <= letrasPorLinha)
        {
            return (linhas, ocupadas + 1 + letras);
        }

        int linhasInteiras = (letras - 1) / letrasPorLinha;
        return (linhas + linhasInteiras + (ocupadas > 0 ? 1 : 0), letras - (linhasInteiras * letrasPorLinha));
    }
}
