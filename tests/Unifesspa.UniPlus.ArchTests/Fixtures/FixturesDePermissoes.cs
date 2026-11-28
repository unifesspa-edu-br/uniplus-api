namespace Unifesspa.UniPlus.ArchTests.Fixtures;

using Unifesspa.UniPlus.Authorization.Catalogo;

/// <summary>Contraprova da regra dos enums de permissões: um enum declarado fora da lista do produto.</summary>
internal static class FixturesDePermissoes
{
    [ModuloDePermissoes("exemplo")]
    internal enum EnumForaDaLista
    {
        Nenhum = 0,
    }
}
