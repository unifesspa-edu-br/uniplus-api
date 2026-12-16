namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

internal static class EnvioComCadastroEmAnaliseNoEnvelope
{
    internal const string Chave = "permiteEnviarComOCadastroEmAnalise";

    internal static string[] Chaves(string versao) => versao switch
    {
        "0.0.59" => [],
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => [Chave],
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static void Escrever(JsonObject formulario, bool? valor) => formulario[Chave] = valor;

    internal static bool? Ler(LeitorEnvelope leitor, JsonObject formulario, string caminho) =>
        leitor.Falhou || Chaves(leitor.SchemaVersion).Length == 0 || formulario[Chave] is null
            ? null : leitor.Booleano(formulario, Chave, caminho);
}
