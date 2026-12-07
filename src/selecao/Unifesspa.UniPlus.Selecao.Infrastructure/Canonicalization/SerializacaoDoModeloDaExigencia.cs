namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class SerializacaoDoModeloDaExigencia
{
    internal static JsonObject? Serializar(ModeloDaExigencia? modelo) => modelo is null ? null : new JsonObject
    {
        ["modeloId"] = modelo.ModeloId,
        ["nome"] = HashCanonicalComputer.NormalizeNfc(modelo.Nome),
        ["arquivos"] = new JsonArray([.. modelo.Arquivos.OrderBy(static a => a.Formato).Select(static a => (JsonNode)Arquivo(a))]),
    };

    private static JsonObject Arquivo(ArquivoDoModeloDaExigencia arquivo)
    {
        JsonObject objeto = new()
        {
            ["formato"] = arquivo.Formato.Codigo(),
            ["tamanhoBytes"] = arquivo.TamanhoBytes,
            ["hashSha256"] = arquivo.HashSha256,
            ["chaveNoAcervo"] = arquivo.ChaveNoAcervo
        };
        ContextoDosRotulos.Acrescentar(objeto, "formato", (FormatoDoArquivoDoModelo?)arquivo.Formato);
        return objeto;
    }
}
