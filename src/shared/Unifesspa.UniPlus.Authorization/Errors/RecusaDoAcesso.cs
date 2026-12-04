namespace Unifesspa.UniPlus.Authorization.Errors;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Preserva a recusa da porta, salvo quando o aceite do termo está pendente.</summary>
public static class RecusaDoAcesso
{
    /// <summary>Escolhe o erro compartilhado para o aceite pendente.</summary>
    public static DomainError Para(ResultadoDoAcesso resultado, DomainError recusa) =>
        resultado == ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente
            ? ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente
            : recusa;
}
