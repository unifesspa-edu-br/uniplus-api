namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// Cada exemplo publicado com o esquema serve de modelo para quem escreve um arquivo: o servidor aceita todos, e o mesmo arquivo
/// analisado sobre a versão que ele criou não muda nada. O exemplo novo na pasta entra sozinho.
/// </summary>
public sealed class ExemplosDoEsquemaNaRetificacaoTests
{
    private static readonly string Pasta = Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "exemplos");

    public static TheoryData<string> Exemplos => [.. Directory.EnumerateFiles(Pasta, "*.json").Select(static caminho => Path.GetFileName(caminho)).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Recusas_Exemplo_NaoTemNenhuma(string arquivo) => string.Join('\n', RecusasDoEsquema(Escrito(arquivo)).Concat(Recusas(Exemplo(arquivo)))).Should().BeEmpty();

    [Theory]
    [MemberData(nameof(Exemplos))]
    public void Comparar_ExemploContraAPropriaVersao_NaoApontaDiferenca(string arquivo) =>
        string.Join('\n', DiferencasContraAPropriaVersao(Exemplo(arquivo))).Should().BeEmpty();

    // A importação ignora os campos só de leitura que o exemplo mostra.
    private static JsonObject Exemplo(string arquivo)
    {
        JsonObject documento = Escrito(arquivo);
        new NormalizacaoDoDocumento(Forma).Normalizar(documento).Should().BeEmpty();
        return documento;
    }

    private static JsonObject Escrito(string arquivo) => JsonNode.Parse(File.ReadAllText(Path.Join(Pasta, arquivo)))!.AsObject();
}
