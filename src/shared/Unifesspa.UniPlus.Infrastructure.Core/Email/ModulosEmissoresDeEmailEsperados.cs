namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

public sealed class ModulosEmissoresDeEmailEsperados(IEnumerable<string> modulos)
{
    public IReadOnlyCollection<string> Modulos { get; } = Array.AsReadOnly(modulos.ToArray());
}
