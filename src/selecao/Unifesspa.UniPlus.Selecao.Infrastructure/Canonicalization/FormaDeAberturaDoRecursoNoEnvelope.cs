namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A forma de abertura do recurso, nos parâmetros do recurso da fase e da etapa, com o rótulo congelado ao lado do código. A chave só
/// existe no envelope 0.0.60, onde é obrigatória e leva null quando o recurso não a declara; no 0.0.59 ela é recusada.
/// </summary>
internal static class FormaDeAberturaDoRecursoNoEnvelope
{
    internal const string Chave = "formaDeAberturaDoRecurso";

    internal static string[] ChavesDaVersao(string versao) => versao switch
    {
        "0.0.59" => [],
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => [Chave],
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static void Escrever(JsonObject parametros, FormaDeAberturaDoRecurso? forma)
    {
        parametros[Chave] = forma?.Codigo();
        ContextoDosRotulos.Acrescentar(parametros, Chave, forma);
    }

    /// <summary>Lê o código que a versão do envelope guarda, como texto: quem confere o código é o domínio, na reidratação.</summary>
    internal static string? Ler(LeitorEnvelope leitor, JsonObject parametros, string path) =>
        ChavesDaVersao(leitor.SchemaVersion).Length == 0 ? null : leitor.TextoOpcional(parametros, Chave, path);
}
