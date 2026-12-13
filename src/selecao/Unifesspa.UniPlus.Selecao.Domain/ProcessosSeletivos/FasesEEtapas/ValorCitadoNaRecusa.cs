namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>O valor que a mensagem de recusa cita, cortado para caber no texto: até 60 caracteres, contando a reticência.</summary>
internal static class ValorCitadoNaRecusa
{
    internal const int Limite = 60;

    internal static string De(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);

        return valor.Length <= Limite ? valor : string.Concat(valor.AsSpan(0, Limite - 1), "…");
    }
}
