namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A justificativa que a decisão e a devolução da proposta exigem. O texto só é guardado cifrado.</summary>
internal static class JustificativaDoJulgamento
{
    internal const int TamanhoMaximoEmCaracteres = 2000;

    internal static bool EhValida(string? texto)
    {
        string? aparado = texto?.Trim();
        return !string.IsNullOrEmpty(aparado) && aparado.Length <= TamanhoMaximoEmCaracteres && !aparado.Contains('\0');
    }

    internal static IEnumerable<FieldError> Recusas(string? texto)
    {
        if (!EhValida(texto)) { yield return new("justificativa", JulgamentoDeRecursoErrors.JustificativaInvalida()); }
    }
}
