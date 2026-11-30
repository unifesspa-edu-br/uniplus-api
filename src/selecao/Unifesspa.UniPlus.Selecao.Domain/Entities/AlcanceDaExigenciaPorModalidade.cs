namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class AlcanceDaExigenciaPorModalidade
{
    public static bool PodeAlcancar(Aplicabilidade aplicabilidade, IReadOnlyCollection<CondicaoGatilho> condicoes, string modalidadeCodigo, DadosDeModalidade dadosDeModalidade)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modalidadeCodigo);
        ArgumentNullException.ThrowIfNull(dadosDeModalidade);

        if (aplicabilidade == Aplicabilidade.Geral)
        {
            return true;
        }

        return condicoes.Count > 0 && condicoes
            .GroupBy(static c => c.Clausula)
            .Any(clausula => ClausulaPodeAlcancar(clausula, modalidadeCodigo, dadosDeModalidade));
    }

    private static bool ClausulaPodeAlcancar(
        IEnumerable<CondicaoGatilho> clausula, string modalidadeCodigo, DadosDeModalidade dadosDeModalidade)
    {
        List<IGrouping<string, CondicaoGatilho>> porDadoDeModalidade = [.. clausula
            .Where(c => dadosDeModalidade.Contem(c.Dado))
            .GroupBy(static c => c.Dado, StringComparer.Ordinal)];

        return porDadoDeModalidade.Count == 0
            || porDadoDeModalidade.Any(dado => dado.All(c => CondicaoDeModalidadeSatisfeitaPor(c.ParaCondicaoDnf(), modalidadeCodigo)));
    }

    private static bool CondicaoDeModalidadeSatisfeitaPor(CondicaoDnf condicao, string modalidadeCodigo) =>
        condicao.Operador switch
        {
            Operador.Igual => Igual(condicao.Valor, modalidadeCodigo),
            Operador.AlgumDe => Contem(condicao.Valor, modalidadeCodigo),
            Operador.Diferente => condicao.Valor.ValueKind == JsonValueKind.String && !Igual(condicao.Valor, modalidadeCodigo),
            Operador.NenhumDe => condicao.Valor.ValueKind == JsonValueKind.Array && !Contem(condicao.Valor, modalidadeCodigo),
            _ => false,
        };

    private static bool Igual(JsonElement valor, string modalidadeCodigo) =>
        valor.ValueKind == JsonValueKind.String && string.Equals(valor.GetString(), modalidadeCodigo, StringComparison.Ordinal);

    private static bool Contem(JsonElement valor, string modalidadeCodigo) =>
        valor.ValueKind == JsonValueKind.Array && valor.EnumerateArray().Any(item => Igual(item, modalidadeCodigo));
}
