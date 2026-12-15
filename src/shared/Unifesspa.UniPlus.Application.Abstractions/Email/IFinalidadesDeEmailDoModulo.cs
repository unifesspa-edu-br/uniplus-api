namespace Unifesspa.UniPlus.Application.Abstractions.Email;

/// <summary>Declara as finalidades de e-mail emitidas pelo próprio módulo.</summary>
public interface IFinalidadesDeEmailDoModulo
{
    IReadOnlyCollection<string> Finalidades { get; }
}
