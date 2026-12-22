namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Trocar a ordem das alternativas, das comparações ou dos valores de uma condição nunca muda quem precisa enviar o documento, em
/// todas as combinações de respostas, inclusive a pergunta sem resposta, a que não se aplica e a que a pessoa não informou.
/// </summary>
public sealed class CondicaoDaExigenciaEmOutraOrdemTests
{
    private static readonly string[] Alternativas =
    [
        """[{"codigoDoDado":"ESCOLHA","operador":"ALGUM_DE","valor":["A","B"]},{"codigoDoDado":"IDADE","operador":"MAIOR_IGUAL","valor":18},{"codigoDoDado":"COTA","operador":"IGUAL","valor":true}]""",
        """[{"codigoDoDado":"ESCOLHA","operador":"NENHUM_DE","valor":["B","C"]},{"codigoDoDado":"COTA","operador":"IGUAL","valor":false}]""",
        """[{"codigoDoDado":"IDADE","operador":"MENOR_IGUAL","valor":17}]""",
    ];

    private static readonly DadoResolvido[] SemValor = [DadoResolvido.Indeterminado(), DadoResolvido.NaoAplicavel(), DadoResolvido.NaoInformado()];

    [Fact]
    public void Avaliar_CondicaoEmQualquerOrdem_DaOMesmoResultadoParaTodasAsRespostas()
    {
        JsonArray declarada = JsonNode.Parse($"[{string.Join(',', Alternativas)}]")!.AsArray();
        PredicadoDnf[] emOutraOrdem = [.. EmTodasAsOrdens(declarada).Select(Predicado)];
        Dictionary<string, DadoResolvido>[] respostas = [.. CombinacoesDeRespostas()];
        Ternario[] esperados = [.. respostas.Select(Predicado(declarada).Avaliar)];

        emOutraOrdem.Should().HaveCount(288);
        esperados.Distinct().Should().HaveCount(3, "as respostas têm de alcançar os três resultados");
        emOutraOrdem.Should().OnlyContain(condicao => respostas.Select(condicao.Avaliar).SequenceEqual(esperados));
    }

    private static PredicadoDnf Predicado(JsonNode condicao) => PredicadoDnfJson.DeJson(JsonSerializer.SerializeToElement(condicao)).Value!;

    // Toda ordem das listas, em qualquer profundidade; a propriedade do objeto não tem ordem.
    private static IEnumerable<JsonNode> EmTodasAsOrdens(JsonNode no) => no switch
    {
        JsonArray lista => Permutacoes([.. lista.Select(static item => item!)])
            .SelectMany(static itens => Combinar(itens)).Select(static itens => new JsonArray([.. itens.Select(static item => item.DeepClone())])),
        JsonObject comparacao => EmTodasAsOrdens(comparacao["valor"]!).Select(valor =>
        {
            JsonObject outra = comparacao.DeepClone().AsObject();
            outra["valor"] = valor.DeepClone();
            return outra;
        }),
        _ => [no],
    };

    private static IEnumerable<JsonNode[]> Combinar(JsonNode[] itens) =>
        itens.Aggregate((IEnumerable<JsonNode[]>)[[]], static (anteriores, item) =>
            anteriores.SelectMany(anterior => EmTodasAsOrdens(item).Select(outro => (JsonNode[])[.. anterior, outro])));

    private static IEnumerable<JsonNode[]> Permutacoes(JsonNode[] itens) => itens.Length <= 1
        ? [itens]
        : itens.SelectMany((item, posicao) => Permutacoes([.. itens[..posicao], .. itens[(posicao + 1)..]]).Select(resto => (JsonNode[])[item, .. resto]));

    private static IEnumerable<Dictionary<string, DadoResolvido>> CombinacoesDeRespostas() =>
        from escolha in Respostas("\"A\"", "\"B\"", "\"C\"")
        from idade in Respostas("17", "18")
        from cota in Respostas("true", "false")
        select new Dictionary<string, DadoResolvido>(StringComparer.Ordinal) { ["ESCOLHA"] = escolha, ["IDADE"] = idade, ["COTA"] = cota };

    private static IEnumerable<DadoResolvido> Respostas(params string[] valores) =>
        [.. valores.Select(static valor => DadoResolvido.Resolvido(JsonSerializer.Deserialize<JsonElement>(valor))), .. SemValor];
}
