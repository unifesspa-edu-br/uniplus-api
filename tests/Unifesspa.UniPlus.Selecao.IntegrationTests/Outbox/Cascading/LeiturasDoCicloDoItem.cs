namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

/// <summary>Um item previsto do edital como a consulta dos itens o devolve: a situação no ciclo vigente e as publicações dos ciclos anteriores.</summary>
internal sealed record ItemPrevistoLido(
    string Situacao,
    int Ciclo,
    Guid? AtoId,
    IReadOnlyList<Guid> PublicacoesAnteriores,
    bool PodePublicar,
    string? CodigoDoImpedimento,
    string? MensagemDoImpedimento)
{
    internal static ItemPrevistoLido De(JsonElement item) => new(
        item.GetProperty("situacao").GetProperty("codigo").GetString()!,
        item.GetProperty("ciclo").GetInt32(),
        PropriedadeOpcional.De(item, "ato") is { } ato ? ato.GetProperty("id").GetGuid() : null,
        [.. item.GetProperty("publicacoesAnteriores").EnumerateArray().Select(static anterior => anterior.GetProperty("id").GetGuid())],
        item.GetProperty("podePublicar").GetBoolean(),
        PropriedadeOpcional.De(item, "impedimento") is { } impedimento ? impedimento.GetProperty("motivo").GetProperty("codigo").GetString() : null,
        PropriedadeOpcional.De(item, "impedimento") is { } comMensagem ? comMensagem.GetProperty("mensagem").GetString() : null);
}

/// <summary>Um ato do processo como a consulta administrativa o devolve, só com o que liga a publicação ao ciclo do item.</summary>
internal sealed record AtoLido(Guid Id, int? CicloDoItem, Guid? PublicacaoSubstituidaId)
{
    internal static AtoLido De(JsonElement ato) => new(
        ato.GetProperty("id").GetGuid(),
        PropriedadeOpcional.De(ato, "cicloDoItem") is { } ciclo ? ciclo.GetInt32() : null,
        PropriedadeOpcional.De(ato, "publicacaoSubstituidaId") is { } substituida ? substituida.GetGuid() : null);
}

/// <summary>A propriedade que a resposta pode trazer ausente ou nula.</summary>
internal static class PropriedadeOpcional
{
    internal static JsonElement? De(JsonElement objeto, string nome) =>
        objeto.TryGetProperty(nome, out JsonElement valor) && valor.ValueKind != JsonValueKind.Null ? valor : null;
}
