namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using System.Globalization;

/// <summary>Um período de trabalho conferido, em UTC e com a precisão que o banco guarda.</summary>
internal sealed record PeriodoConferido(int? NumeroDaChamada, DateTimeOffset IniciaEm, DateTimeOffset TerminaEm)
{
    private const string FormatoDoInstante = "yyyy-MM-dd'T'HH:mm:ss.FFFFFF'Z'";

    /// <summary>Os períodos por extenso, em ordem de início, como ficam no registro das mudanças; nulo quando não há nenhum.</summary>
    internal static string? PorExtenso(IEnumerable<PeriodoConferido> periodos)
    {
        string texto = string.Join("; ", periodos.OrderBy(static periodo => periodo.IniciaEm).Select(static periodo => periodo.PorExtenso()));
        return texto.Length == 0 ? null : texto;
    }

    private string PorExtenso()
    {
        string horario = $"{Instante(IniciaEm)} a {Instante(TerminaEm)}";
        return NumeroDaChamada is { } numero ? string.Create(CultureInfo.InvariantCulture, $"chamada {numero}: {horario}") : horario;
    }

    private static string Instante(DateTimeOffset instante) => instante.ToString(FormatoDoInstante, CultureInfo.InvariantCulture);
}
