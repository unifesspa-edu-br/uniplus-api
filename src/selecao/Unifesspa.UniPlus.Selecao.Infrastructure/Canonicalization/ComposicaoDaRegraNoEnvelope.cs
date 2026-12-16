namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A faixa de integrantes e o vice-presidente dentro do bloco da regra de deliberação. Nulos quando a banca não os declara.
/// Os envelopes que não guardam esses campos os recusam, e a leitura assume a banca sem faixa e sem vice declarado.
/// </summary>
internal static class ComposicaoDaRegraNoEnvelope
{
    internal static readonly string[] Chaves = ["faixaDeIntegrantes", "temVicePresidente"];

    private static readonly string[] ChavesDaFaixa = ["minimo", "maximo"];

    internal static void Escrever(JsonObject regra, FaixaDeIntegrantes? faixa, bool? temVicePresidente)
    {
        regra["faixaDeIntegrantes"] = faixa is null ? null : new JsonObject { ["minimo"] = faixa.Minimo, ["maximo"] = faixa.Maximo };
        regra["temVicePresidente"] = temVicePresidente;
    }

    /// <summary>Se o envelope da versão guarda a composição da regra; nas versões que não a guardam, as chaves são recusadas.</summary>
    internal static bool Guarda(string versao) => versao switch
    {
        "0.0.59" => false,
        "0.0.60" or SnapshotPublicacaoCanonicalizer.SchemaVersionAtual => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static (FaixaDeIntegrantes? Faixa, bool? TemVicePresidente) Ler(LeitorEnvelope leitor, JsonObject regra, string path)
    {
        if (leitor.Falhou || !Guarda(leitor.SchemaVersion))
        {
            return (null, null);
        }

        FaixaDeIntegrantes? faixa = LerFaixa(leitor, regra, path);
        return (faixa, LerVice(leitor, regra, path));
    }

    private static FaixaDeIntegrantes? LerFaixa(LeitorEnvelope leitor, JsonObject regra, string path)
    {
        JsonObject? bloco = leitor.ObjetoOpcional(regra, "faixaDeIntegrantes", path);
        if (leitor.Falhou || bloco is null)
        {
            return null;
        }

        string pathDaFaixa = $"{path}.faixaDeIntegrantes";
        leitor.ExigirChaves(bloco, pathDaFaixa, ChavesDaFaixa);
        int minimo = leitor.Inteiro(bloco, "minimo", pathDaFaixa);
        int maximo = leitor.Inteiro(bloco, "maximo", pathDaFaixa);
        return leitor.Falhou ? null : new FaixaDeIntegrantes(minimo, maximo);
    }

    private static bool? LerVice(LeitorEnvelope leitor, JsonObject regra, string path)
    {
        if (leitor.Falhou || regra["temVicePresidente"] is not JsonNode node)
        {
            return null;
        }

        return node.GetValueKind() is JsonValueKind.True or JsonValueKind.False
            ? node.GetValue<bool>()
            : leitor.Malformado<bool?>($"{path}.temVicePresidente", "esperado um booleano ou null.");
    }
}
