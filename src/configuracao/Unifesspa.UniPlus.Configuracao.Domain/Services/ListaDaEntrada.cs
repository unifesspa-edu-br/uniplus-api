namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Uma lista do conteúdo enviado e a posição que cada parte lida ocupava nela. O campo de uma recusa
/// que conta as partes lidas volta à posição que veio.
/// </summary>
/// <param name="Caminho">O caminho da lista, sem a posição.</param>
/// <param name="Posicoes">A posição de entrada de cada parte lida, na ordem em que foi lida.</param>
public sealed record ListaDaEntrada(string Caminho, IReadOnlyList<int> Posicoes)
{
    /// <summary>Traduz cada recusa para a posição enviada, preservando a ordem.</summary>
    public static IEnumerable<FieldError> NasPosicoes(IEnumerable<FieldError> erros, params ListaDaEntrada[] listas)
    {
        ArgumentNullException.ThrowIfNull(erros);
        return erros.Select(erro => erro.Field is { } campo
            ? erro with { Field = listas.Select(l => l.NaPosicaoDaEntrada(campo)).FirstOrDefault(static c => c is not null) ?? campo }
            : erro);
    }

    /// <summary>
    /// O campo na posição de entrada, ou nulo quando não é de uma parte desta lista. O campo é o da parte
    /// inteira ou de dentro dela, depois de um ponto: a posição 1 não casa com a 10.
    /// </summary>
    public string? NaPosicaoDaEntrada(string? campo)
    {
        if (campo is null || PosicaoLida(campo) is not var (lida, fecha))
        {
            return null;
        }

        string dentro = campo[(fecha + 1)..];
        return dentro.Length == 0 || dentro[0] == '.' ? $"{Caminho}[{Posicoes[lida]}]{dentro}" : null;
    }

    /// <summary>A posição lida entre colchetes depois do caminho da lista e onde o colchete fecha.</summary>
    private (int Lida, int Fecha)? PosicaoLida(string campo)
    {
        int abre = Caminho.Length;
        if (!campo.StartsWith(Caminho, StringComparison.Ordinal) || campo.Length <= abre || campo[abre] != '[')
        {
            return null;
        }

        int fecha = campo.IndexOf(']', abre);
        return fecha > abre
            && int.TryParse(campo.AsSpan(abre + 1, fecha - abre - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int lida)
            && lida < Posicoes.Count
                ? (lida, fecha)
                : null;
    }
}
