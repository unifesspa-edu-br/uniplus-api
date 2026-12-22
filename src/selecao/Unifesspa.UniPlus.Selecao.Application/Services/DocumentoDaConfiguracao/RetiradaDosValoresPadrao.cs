namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Retira a propriedade escrita com o valor que o esquema declara para a omissão: escrevê-lo e omiti-lo dizem o mesmo.</summary>
internal static class RetiradaDosValoresPadrao
{
    private const string Forma = "forma";
    private const string QuantidadeMinima = "quantidadeMinima";

    public static void Retirar(IReadOnlyList<NoDoDocumento> nos)
    {
        foreach (NoDoDocumento no in nos.Where(static no => no.Valor is JsonObject))
        {
            JsonObject objeto = (JsonObject)no.Valor;
            string[] iguaisAoPadrao = [.. objeto.Where(propriedade => IgualAoPadrao(no.Forma, propriedade) && AdmiteOPadrao(objeto, propriedade.Key))
                .Select(static propriedade => propriedade.Key)];
            foreach (string nome in iguaisAoPadrao)
            {
                objeto.Remove(nome);
            }
        }
    }

    private static bool IgualAoPadrao(FormaDoNo forma, KeyValuePair<string, JsonNode?> propriedade) =>
        forma.Propriedades.GetValueOrDefault(propriedade.Key)?.ValorNaOmissao is { } padrao && JsonNode.DeepEquals(padrao, propriedade.Value);

    // O grupo que exige todos os itens não tem quantidade mínima, nem a padrão: escrevê-la ali é erro de quem escreveu, e não omissão.
    private static bool AdmiteOPadrao(JsonObject objeto, string nome) =>
        nome != QuantidadeMinima || objeto[Forma] is not JsonValue forma || !forma.TryGetValue(out string? codigo)
        || codigo != FormaDeComprovacao.TodosOsItens.Codigo();
}
