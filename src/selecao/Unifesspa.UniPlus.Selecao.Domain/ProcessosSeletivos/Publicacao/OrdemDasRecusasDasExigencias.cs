namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

internal static class OrdemDasRecusasDasExigencias
{
    internal static IReadOnlyList<FieldError> NoDocumento(IEnumerable<FieldError> causas, OrigemNoDocumento origem)
    {
        FieldError[] todas = [.. causas];
        Queue<FieldError> ordenadas = new(todas.Where(causa => Posicao(causa, origem).HasValue)
            .OrderBy(causa => Posicao(causa, origem)));
        return [.. todas.Select(causa => Posicao(causa, origem).HasValue ? ordenadas.Dequeue() : causa)];
    }

    private static int? Posicao(FieldError causa, OrigemNoDocumento origem)
    {
        string? campo = causa.Field;
        string prefixo = campo?.StartsWith("exigencias[", StringComparison.Ordinal) == true
            ? "exigencias[" : PartesRecusadasDasExigencias.ListaDasExigencias + "[";
        if (campo?.StartsWith(prefixo, StringComparison.Ordinal) != true) return null;
        int fim = campo.IndexOf(']', prefixo.Length);
        return fim > prefixo.Length && int.TryParse(campo.AsSpan(prefixo.Length, fim - prefixo.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int posicao)
            ? origem.PosicaoDeOrigem(PartesRecusadasDasExigencias.ListaDasExigencias, posicao) : null;
    }
}
