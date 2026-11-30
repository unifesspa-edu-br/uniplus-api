namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoFormularioPeloEndpoint;

/// <summary>
/// O valor da condição de exibição, na gravação dos itens do formulário do processo: ausente ou nulo é recusado com 422 no campo
/// <c>valor</c> da condição, para qualquer operador, junto das demais recusas do pedido; nunca vira erro interno.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ValorDaCondicaoNoFormularioDoProcessoEndpointTests
{
    private const string CodigoDeObrigatorio = "uniplus.validacao.obrigatorio";

    private readonly CascadingFixture _fixture;

    public ValorDaCondicaoNoFormularioDoProcessoEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    public static TheoryData<string, bool> OperadoresSemValor
    {
        get
        {
            TheoryData<string, bool> dados = [];
            foreach (string operador in new[] { "IGUAL", "ALGUM_DE" })
            {
                dados.Add(operador, false);
                dados.Add(operador, true);
            }

            return dados;
        }
    }

    [Theory(DisplayName = "A condição sem valor, ausente ou nulo, é recusada com 422 no campo valor, qualquer que seja o operador")]
    [MemberData(nameof(OperadoresSemValor))]
    public async Task Rascunho_CondicaoSemValor_422NoCampoValor(string operador, bool nulo)
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Rascunho_CondicaoSemValor_422NoCampoValor));

        HttpResponseMessage resposta = await ctx.PutDadosAsync([ItemQueExibeQuando(Condicao(operador, nulo))]);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static e => (e.GetProperty("field").GetString()!, e.GetProperty("code").GetString()))
            .Should().ContainSingle(e => e.Item1.EndsWith(".valor", StringComparison.Ordinal) && e.Item2 == CodigoDeObrigatorio);
    }

    [Theory(DisplayName = "A condição sem valor sai junto das demais recusas do pedido")]
    [MemberData(nameof(OperadoresSemValor))]
    public async Task Rascunho_CondicaoSemValorEOutraRecusa_SaemJuntas(string operador, bool nulo)
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Rascunho_CondicaoSemValorEOutraRecusa_SaemJuntas));

        HttpResponseMessage resposta = await ctx.PutDadosAsync(
            [ItemQueExibeQuando(Condicao(operador, nulo)), FormularioDeInscricaoHttp.Item("V", 1, "V", "ESCOLHA_UNICA", "NUNCA")]);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        string?[] campos = [.. problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())];
        campos.Should().Contain(campo => campo!.EndsWith(".valor", StringComparison.Ordinal));
        campos.Should().Contain(campo => campo!.StartsWith("itens[1]", StringComparison.Ordinal));
    }

    private static object ItemQueExibeQuando(Dictionary<string, object?> condicao) =>
        FormularioDeInscricaoHttp.Item("BAIXA_RENDA", 0, "Baixa renda", "SIM_OU_NAO", "NUNCA", exibicao: new[] { new[] { condicao } });

    private static Dictionary<string, object?> Condicao(string operador, bool nulo)
    {
        Dictionary<string, object?> condicao = new() { ["dado"] = "COR_RACA", ["operador"] = operador };
        if (nulo)
        {
            condicao["valor"] = null;
        }

        return condicao;
    }
}
