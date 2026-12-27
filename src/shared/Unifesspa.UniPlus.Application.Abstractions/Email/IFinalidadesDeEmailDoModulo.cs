namespace Unifesspa.UniPlus.Application.Abstractions.Email;

using System.Collections.Frozen;

/// <summary>Declara as finalidades de e-mail emitidas pelo próprio módulo.</summary>
public interface IFinalidadesDeEmailDoModulo
{
    string Modulo { get; }

    IReadOnlyCollection<string> Finalidades { get; }

    /// <summary>
    /// As finalidades cujo e-mail perde a serventia em pouco tempo, com o prazo para o envio começar. Cada
    /// uma também consta em <see cref="Finalidades"/>.
    /// </summary>
    IReadOnlyDictionary<string, TimeSpan> PrazosCurtos => FrozenDictionary<string, TimeSpan>.Empty;
}
