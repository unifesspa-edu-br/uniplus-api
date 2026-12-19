namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// Localização e leitura das golden fixtures do envelope canônico.
/// </summary>
internal static class FixtureDoEnvelope
{
    /// <summary>
    /// Nome da fixture da versão corrente; as versões anteriores são preservadas em arquivos próprios.
    /// </summary>
    private const string NomeDaFixture = "envelope.json";

    // A variante com preenchimento é uma segunda fixture da MESMA versão de schema, não
    // uma versão nova: nome próprio, fora da chave por schema_version.
    private const string NomeDaFixturePreenchimento = "envelope-preenchimento.json";

    /// <summary>Versão de schema que as golden fixtures congelam, declarada ao lado delas.</summary>
    private const string NomeDaVersaoDeclarada = "schema-version.txt";

    internal static string? LerFixture() => LerSeExistir(CaminhoDaFixture());

    internal static string? LerFixturePreenchimento() => LerSeExistir(CaminhoDaFixturePreenchimento());

    internal static string CaminhoDaVersaoDeclarada() => CaminhoNoBinario(NomeDaVersaoDeclarada);

    private static string? LerSeExistir(string caminho) => File.Exists(caminho) ? File.ReadAllText(caminho).Trim() : null;

    private static string CaminhoDaFixture() => CaminhoNoBinario(NomeDaFixture);

    private static string CaminhoDaFixturePreenchimento() => CaminhoNoBinario(NomeDaFixturePreenchimento);

    private static string CaminhoNoBinario(string nome) => Path.Join(
        AppContext.BaseDirectory,
        "ProcessosSeletivos",
        "Fixtures",
        nome);

}
