namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

internal static class EnvioComCadastroEmAnaliseNoEnvelope
{
    internal const string Chave = "permiteEnviarComOCadastroEmAnalise";

    internal static string[] Chaves(string versao) =>
        VersoesDoEnvelope.GuardaAsDeclaracoesDaVersao0060(versao) ? [Chave] : [];

    internal static void Escrever(JsonObject formulario, bool? valor) => formulario[Chave] = valor;

    internal static bool? Ler(LeitorEnvelope leitor, JsonObject formulario, string caminho) =>
        leitor.Falhou || Chaves(leitor.SchemaVersion).Length == 0 || formulario[Chave] is null
            ? null : leitor.Booleano(formulario, Chave, caminho);
}
