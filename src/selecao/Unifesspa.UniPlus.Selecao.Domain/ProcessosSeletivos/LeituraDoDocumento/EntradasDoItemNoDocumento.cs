namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// A restrição de valor e o impedimento do item como o documento os escreve, na forma que as regras do formulário leem. O documento
/// traz a data como texto (AAAA-MM-DD); a que não tem essa forma chega ausente, e a regra de domínio da faixa recusa a falta.
/// </summary>
internal static class EntradasDoItemNoDocumento
{
    private const string FormatoDaData = "yyyy-MM-dd";

    internal static RestricaoValorInput Restricao(RestricaoDeValorNoDocumento restricao, decimal? minimo, decimal? maximo) =>
        new(
            restricao.Tipo ?? string.Empty,
            minimo,
            maximo,
            [.. restricao.Entradas.Select(static entrada => new OpcoesCondicionadasInput(entrada.Valores, CondicoesDoDocumento.Entrada(entrada.Quando)))],
            restricao.CodigosDosDados,
            Limite(restricao.DataMinima),
            Limite(restricao.DataMaxima));

    internal static ImpedimentoInput? Impedimento(ImpedimentoNoDocumento? impedimento) =>
        impedimento is null ? null : new(CondicoesDoDocumento.Entrada(impedimento.Quando), impedimento.Mensagem);

    private static LimiteDeDataInput? Limite(LimiteDeDataNoDocumento? limite) =>
        limite is null ? null : new(limite.ReferenciaDaData ?? string.Empty, Data(limite.Data), limite.Anos, limite.Dias);

    internal static DateOnly? Data(string? texto) =>
        DateOnly.TryParseExact(texto, FormatoDaData, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly data) ? data : null;
}
