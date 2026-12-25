namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static ProcessoComDoisFormulariosNaHabilitacaoDeTeste;

/// <summary>Dois formulários obrigatórios da mesma convocação, um deles condicionado a uma resposta da inscrição. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DoisFormulariosDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string Habilitacao = FormulariosDoProcessoDeTeste.Habilitacao;

    private static readonly object Familia = new
    {
        grupos = new Dictionary<string, object[]>
        {
            [ProcessoComHabilitacaoDeTeste.GrupoDaFamilia] =
                [new { id = "candidata", respostas = new Dictionary<string, string> { ["RENDA_DO_MEMBRO"] = "1200" } }],
        },
    };

    private static readonly object Pescadora = new { respostas = new Dictionary<string, bool> { [PerguntaDoComplemento] = true } };

    [Theory(DisplayName = "O formulário da convocação já traz a resposta da inscrição de que ele depende, sem perguntar de novo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Abrir_PerguntaCondicionadaAInscricao_JaConheceAResposta(bool trabalhadoraRural)
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(
            $"{nameof(Abrir_PerguntaCondicionadaAInscricao_JaConheceAResposta)}_{trabalhadoraRural}", trabalhadoraRural);
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];

        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, Complemento));

        aberto.GetProperty("dadosConhecidos").GetProperty(PerguntaDaInscricao).GetBoolean().Should().Be(trabalhadoraRural);
        aberto.GetProperty("respostas").EnumerateObject().Should().BeEmpty("a resposta é da inscrição, e não deste formulário");
        // A pergunta do complemento é obrigatória só para quem respondeu «sim» na inscrição.
        using HttpResponseMessage semResposta = await candidata.EnviarFormularioAsync(
            convocacao, Complemento, new { }, aberto.GetProperty("eTag").GetString());
        semResposta.StatusCode.Should().Be(
            trabalhadoraRural ? HttpStatusCode.UnprocessableEntity : HttpStatusCode.OK, await semResposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Salvar e enviar um formulário não altera o que a pessoa guardou no outro da mesma convocação")]
    public async Task SalvarEEnviar_DoisFormularios_CadaUmFicaComoEstava()
    {
        await using CandidataInscritaDeTeste candidata = await InscreverAsync(nameof(SalvarEEnviar_DoisFormularios_CadaUmFicaComoEstava), true);
        Guid convocacao = (await candidata.ConvocarAsync("LB_EP", candidata.InscricaoId))[0];
        string familia = await SalvarAsync(candidata, convocacao, Habilitacao, Familia);

        string complemento = await SalvarAsync(candidata, convocacao, Complemento, Pescadora);
        (await GuardadoAsync(candidata, convocacao, Habilitacao)).Should().Be(familia).And.Contain("1200");

        await EnviarAsync(candidata, convocacao, Habilitacao);
        (await GuardadoAsync(candidata, convocacao, Complemento)).Should().Be(complemento).And.Contain(PerguntaDoComplemento);

        await EnviarAsync(candidata, convocacao, Complemento);
        (await GuardadoAsync(candidata, convocacao, Habilitacao)).Should().Be(familia);
        await ConferirRespostaDaInscricaoAsync(candidata, convocacao);
    }

    private static async Task ConferirRespostaDaInscricaoAsync(CandidataInscritaDeTeste candidata, Guid convocacao) =>
        (await LerAsync(candidata.AbrirAsync(convocacao, Complemento))).GetProperty("dadosConhecidos")
            .GetProperty(PerguntaDaInscricao).GetBoolean().Should().BeTrue("a resposta da inscrição continua gravada");

    private Task<CandidataInscritaDeTeste> InscreverAsync(string nome, bool trabalhadoraRural) => CandidataInscritaDeTeste.CriarAsync(
        fixture, Montar(nome), new Dictionary<string, JsonElement> { [PerguntaDaInscricao] = JsonSerializer.SerializeToElement(trabalhadoraRural) });

    /// <summary>As respostas, as pessoas e os aceites guardados no formulário.</summary>
    private static async Task<string> GuardadoAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario)
    {
        JsonElement aberto = await LerAsync(candidata.AbrirAsync(convocacao, formulario));
        return $"{aberto.GetProperty("respostas")} {aberto.GetProperty("grupos")} {aberto.GetProperty("aceites")}";
    }

    /// <summary>Salva o rascunho e devolve o que ficou guardado no formulário.</summary>
    private static async Task<string> SalvarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario, object rascunho)
    {
        await LerAsync(candidata.SalvarAsync(convocacao, formulario, rascunho, await ETagAsync(candidata, convocacao, formulario)));
        return await GuardadoAsync(candidata, convocacao, formulario);
    }

    private static async Task EnviarAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario) =>
        await LerAsync(candidata.EnviarFormularioAsync(convocacao, formulario, new { }, await ETagAsync(candidata, convocacao, formulario)));

    private static async Task<string> ETagAsync(CandidataInscritaDeTeste candidata, Guid convocacao, string formulario) =>
        (await LerAsync(candidata.AbrirAsync(convocacao, formulario))).GetProperty("eTag").GetString()!;

    private static async Task<JsonElement> LerAsync(Task<HttpResponseMessage> pedido)
    {
        using HttpResponseMessage resposta = await pedido;
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return corpo;
    }
}
