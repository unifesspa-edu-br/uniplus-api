namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

/// <summary>Os perfis que a instalação cria pela API (<c>scripts/perfis-de-operacao.json</c>) passam pela conferência de textos do domínio.</summary>
public sealed class PerfisDeOperacaoDoRepositorioTests
{
    private const string Protocolo = "protocolo";

    [Fact(DisplayName = "O nome e a descrição de cada perfil de operação cabem nos limites da API")]
    public void Textos_DeCadaPerfil_CabemNosLimites()
    {
        using JsonDocument arquivo = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "scripts", "perfis-de-operacao.json")));
        JsonElement[] perfis = [.. arquivo.RootElement.EnumerateArray()];

        string[] recusas = [.. perfis.SelectMany(static perfil => Recusas(
            perfil.GetProperty("nome").GetString(), perfil.GetProperty("descricao").GetString()))];

        perfis.Should().NotBeEmpty();
        recusas.Should().BeEmpty();
    }

    private static IEnumerable<string> Recusas(string? nome, string? descricao) =>
        TextosDaVersao.Normalizar(nome, descricao, Protocolo).Erros().Select(erro => $"{nome}: {erro.Error.Message}");
}
