namespace Unifesspa.UniPlus.Application.Abstractions.Email;

/// <summary>Declara as finalidades de e-mail emitidas pelo próprio módulo.</summary>
public interface IFinalidadesDeEmailDoModulo
{
    string Modulo { get; }

    IReadOnlyCollection<string> Finalidades { get; }
}
