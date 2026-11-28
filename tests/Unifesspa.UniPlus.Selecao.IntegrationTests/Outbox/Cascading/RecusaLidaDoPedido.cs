namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

/// <summary>Uma causa da recusa 422, como a resposta a traz.</summary>
internal sealed record CausaLida(string Codigo, string? Campo, string Mensagem);

/// <summary>
/// A recusa 422 lida da resposta: as causas na ordem em que vieram. A resposta com uma só causa e sem campo não traz <c>errors</c>,
/// e então a causa é a do código e do detalhe da raiz.
/// </summary>
internal sealed record RecusaLida(IReadOnlyList<CausaLida> Causas)
{
    internal const string CicloNovoNaoDeclarado = "uniplus.selecao.retificacao.ciclo_novo_nao_declarado";
    internal const string CicloNovoSemPreliminarAberto = "uniplus.selecao.retificacao.ciclo_novo_de_item_sem_preliminar_aberto";
    internal const string TerminoDaInscricaoAntecipado = "uniplus.selecao.retificacao.termino_da_inscricao_antecipado";

    internal IEnumerable<string> Codigos => Causas.Select(static causa => causa.Codigo);

    internal static async Task<RecusaLida> DeAsync(HttpResponseMessage resposta)
    {
        ArgumentNullException.ThrowIfNull(resposta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        JsonElement raiz = problema.RootElement;

        return new(raiz.TryGetProperty("errors", out JsonElement erros)
            ? [.. erros.EnumerateArray().Select(Causa)]
            : [new CausaLida(raiz.GetProperty("code").GetString()!, null, raiz.GetProperty("detail").GetString()!)]);
    }

    private static CausaLida Causa(JsonElement erro) => new(
        erro.GetProperty("code").GetString()!,
        erro.TryGetProperty("field", out JsonElement campo) && campo.ValueKind == JsonValueKind.String ? campo.GetString() : null,
        erro.GetProperty("message").GetString()!);
}
