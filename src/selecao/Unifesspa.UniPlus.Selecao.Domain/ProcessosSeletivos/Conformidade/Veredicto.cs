namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As causas encontradas e se a exigência ficou sem julgar por parte recusada ou por não se aplicar ainda.</summary>
internal readonly record struct Veredicto(IReadOnlyList<FieldError> Causas, bool Indeterminado)
{
    internal bool Conforme => Causas.Count == 0 && !Indeterminado;

    internal static Veredicto Atendido => new([], Indeterminado: false);

    internal static Veredicto SemJulgar => new([], Indeterminado: true);

    internal static Veredicto Recusado(IReadOnlyList<FieldError> causas) => new(causas, Indeterminado: false);
}
