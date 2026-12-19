namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class SerializacaoDoPreenchimentoDasVagas
{
    internal static JsonObject? Serializar(PreenchimentoDasVagas? preenchimento) => preenchimento is null ? null : new()
    {
        ["regraDeOcupacao"] = EscritaCanonica.SerializarReferenciaRegra(preenchimento.RegraDeOcupacao),
        ["regraDoQuadroDeRemanejamento"] = EscritaCanonica.SerializarReferenciaRegra(preenchimento.RegraDoQuadro),
        ["regraDoMomentoDoRemanejamento"] = preenchimento.RegraDoMomento is null ? null : EscritaCanonica.SerializarReferenciaRegra(preenchimento.RegraDoMomento),
        ["ordemDeOcupacao"] = Textos(preenchimento.OrdemDeOcupacao.Select(static item => item.ModalidadeCodigo)),
        ["quadroDeRemanejamento"] = new JsonArray([.. preenchimento.Linhas.Select(SerializarLinha)]),
    };

    private static JsonObject SerializarLinha(LinhaDeRemanejamento linha)
    {
        JsonObject objeto = new() { ["modalidadeCodigo"] = linha.ModalidadeCodigo };
        if (linha.Destinos.Count > 0) objeto["destinos"] = Textos(linha.Destinos.Select(static destino => destino.ModalidadeCodigo));
        return objeto;
    }

    private static JsonArray Textos(IEnumerable<string> valores) => new([.. valores.Select(static valor => (JsonNode?)JsonValue.Create(valor))]);
}
