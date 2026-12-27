namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A justificativa que a decisão e a devolução da proposta exigem. O texto só é guardado cifrado.</summary>
internal static class JustificativaDoJulgamento
{
    internal const int TamanhoMaximoEmCaracteres = 2000;

    internal static bool EhValida(string? texto) => TextoSensivel.EhValido(texto, TamanhoMaximoEmCaracteres);

    /// <summary>O texto na forma que se cifra. Só a justificativa já conferida chega aqui.</summary>
    internal static TextoSensivel Texto(string justificativa) => TextoSensivel.Criar(justificativa, TamanhoMaximoEmCaracteres);

    internal static IEnumerable<FieldError> Recusas(string? texto)
    {
        if (!EhValida(texto)) { yield return new("justificativa", JulgamentoDeRecursoErrors.JustificativaInvalida()); }
    }
}
