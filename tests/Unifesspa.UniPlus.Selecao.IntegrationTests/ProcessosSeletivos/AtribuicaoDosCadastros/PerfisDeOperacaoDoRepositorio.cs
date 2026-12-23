namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

/// <summary>Os perfis que a instalação cria (<c>scripts/perfis-de-operacao.json</c>).</summary>
internal static class PerfisDeOperacaoDoRepositorio
{
    internal static string[] PermissoesDo(string perfil)
    {
        using JsonDocument perfis = JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "scripts", "perfis-de-operacao.json")));
        return [.. perfis.RootElement.EnumerateArray().Single(item => item.GetProperty("nome").GetString() == perfil)
            .GetProperty("permissoes").EnumerateArray().Select(static permissao => permissao.GetString()!)];
    }
}
