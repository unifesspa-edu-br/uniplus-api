namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Um formulário que a banca confere: se a pessoa o enviou depois da conclusão e se o prazo dele ainda corre.</summary>
public sealed record FormularioConferido(bool EnviadoDepois, bool PrazoAberto);

/// <summary>A pré-análise concluída só se reabre com envio novo em formulário cujo prazo ainda corre (UNI-REQ-0645).</summary>
public static class ReenvioParaRever
{
    /// <returns>Nada, quando há o que rever; senão, o que falta.</returns>
    public static IReadOnlyList<DomainError> Recusas(IReadOnlyCollection<FormularioConferido> formularios)
    {
        ArgumentNullException.ThrowIfNull(formularios);
        return formularios.Any(static formulario => formulario is { EnviadoDepois: true, PrazoAberto: true })
            ? []
            : OQueFalta(formularios);
    }

    private static DomainError[] OQueFalta(IReadOnlyCollection<FormularioConferido> formularios)
    {
        bool enviado = formularios.Any(static formulario => formulario.EnviadoDepois);
        // Com envio novo, o prazo que conta é o dos formulários enviados; sem nenhum, o de todos.
        bool encerrado = !formularios.Any(formulario => formulario.PrazoAberto && (!enviado || formulario.EnviadoDepois));
        DomainError?[] recusas =
        [
            enviado ? null : PreAnaliseErrors.SemReenvioParaRever(),
            encerrado ? PreAnaliseErrors.PrazoEncerrado() : null,
        ];
        return [.. recusas.OfType<DomainError>()];
    }
}
