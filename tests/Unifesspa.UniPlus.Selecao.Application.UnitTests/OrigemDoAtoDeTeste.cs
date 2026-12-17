namespace Unifesspa.UniPlus.Selecao.Application.UnitTests;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class OrigemDoAtoDeTeste
{
    internal static OrigemDoAtoDaBanca Nova() => new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
}
