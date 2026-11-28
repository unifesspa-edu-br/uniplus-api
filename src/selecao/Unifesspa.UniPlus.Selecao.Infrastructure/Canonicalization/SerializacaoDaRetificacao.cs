namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O bloco <c>retificacao</c> do documento congelado: o ato que a retificação emenda, o motivo e os itens do edital
/// cujo resultado preliminar ela manda publicar de novo, em novo ciclo.
/// </summary>
internal static class SerializacaoDaRetificacao
{
    internal static JsonObject Serializar(RetificacaoDoEdital retificacao) => new()
    {
        ["editalRetificadoId"] = retificacao.EditalRetificadoId,
        ["motivo"] = HashCanonicalComputer.NormalizeNfc(retificacao.Motivo),
        ["ciclosNovos"] = SerializarCiclosNovos(retificacao.CiclosNovos),
    };

    private static JsonArray SerializarCiclosNovos(IEnumerable<IdentidadeDoItemDoEdital> ciclosNovos) => new(
        [.. ciclosNovos.OrderBy(static item => item.Chave, StringComparer.Ordinal)
            .Select(static item => (JsonNode)SerializarItem(item))]);

    private static JsonObject SerializarItem(IdentidadeDoItemDoEdital item)
    {
        JsonObject objeto = new()
        {
            ["lugar"] = SerializarLugar(item),
            ["atoCodigo"] = HashCanonicalComputer.NormalizeNfc(item.AtoCodigo),
            ["papel"] = item.Papel?.Codigo(),
        };
        ContextoDosRotulos.Acrescentar(objeto, "papel", item.Papel);
        return objeto;
    }

    private static JsonObject SerializarLugar(IdentidadeDoItemDoEdital item)
    {
        (Guid? faseId, Guid? etapaId) = IdentidadeDoItemDoEdital.LugarGravadoNaChave(item.Chave)
            ?? throw new InvalidOperationException("A identidade do item do edital não declara o lugar na chave.");

        return new JsonObject
        {
            ["tipo"] = faseId.HasValue ? "FASE" : "ETAPA",
            ["id"] = (faseId ?? etapaId)!.Value.ToString(),
        };
    }
}
