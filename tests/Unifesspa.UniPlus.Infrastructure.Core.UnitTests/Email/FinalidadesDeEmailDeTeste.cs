namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;

internal sealed class FinalidadesDeEmailDeTeste : IFinalidadesDeEmailDoModulo
{
    public string Modulo => "Teste";

    public IReadOnlyCollection<string> Finalidades { get; } = ["instalacao.codigo", "pedido.aprovado", "perfil.perfil_suspenso"];

    public static CatalogoDeFinalidadesDeEmail Catalogo { get; } = new([new FinalidadesDeEmailDeTeste()]);
}
