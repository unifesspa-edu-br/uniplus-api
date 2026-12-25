namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>A escolha da lista de conferência pelas rotas do host real, sobre a fase de um processo publicado.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ListaDeConferenciaDaAnaliseEndpointTests(CascadingFixture fixture)
{
    private const string Erro = "uniplus.selecao.cadastro_de_bancas.";

    [Fact(DisplayName = "A lista escolhida aparece na análise com os itens, quem escolheu e a revisão devolvida")]
    public async Task Escolher_ApareceNaConsulta()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);
        Guid lista = await ListaNoCadastroAsync(cenario);

        using HttpResponseMessage escolhida = await EscolherAsync(cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), lista, "\"0\"");

        escolhida.StatusCode.Should().Be(HttpStatusCode.NoContent, await escolhida.Content.ReadAsStringAsync());
        JsonElement analise = await AnaliseAsync(cenario, conta, cenario.PrimeiraDocumental);
        JsonElement lida = analise.GetProperty("listaDeConferencia");
        (lida.GetProperty("origem").GetProperty("codigo").GetString(), lida.GetProperty("listaId").GetGuid(),
            lida.GetProperty("escolhidaPorNome").GetString(), analise.GetProperty("etagDaListaDeConferencia").GetString())
            .Should().Be(("ESCOLHIDA_PELA_UNIDADE", lista, CenarioDasFormasDeEncaminhamento.NomeDeQuemDefine, escolhida.Headers.ETag!.ToString()));
        TextosDe(lida).Should().Equal("Documento legível", "Documento assinado");
    }

    private static IEnumerable<string?> TextosDe(JsonElement lista) =>
        lista.GetProperty("itens").EnumerateArray().Select(static item => item.GetProperty("texto").GetString());

    [Fact(DisplayName = "A análise da etapa também recebe a lista, pela rota da etapa")]
    public async Task Escolher_NaEtapa()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente, comBancaNaEtapa: true);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar);
        (Guid etapa, Guid banca) = cenario.DaEtapa;
        string rota = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/etapas/{etapa}/bancas/{banca}/lista-de-conferencia";

        using HttpResponseMessage escolhida = await EscolherAsync(cenario, conta, rota, await ListaNoCadastroAsync(cenario), "\"0\"");

        escolhida.StatusCode.Should().Be(HttpStatusCode.NoContent, await escolhida.Content.ReadAsStringAsync());
        (await AnaliseAsync(cenario, conta, banca)).GetProperty("etagDaListaDeConferencia").GetString().Should().Be("\"1\"");
    }

    [Theory(DisplayName = "Cada recusa da escolha sai com o código do contrato")]
    [InlineData(null, 428, Erro + "revisao_nao_informada")]
    [InlineData("*", 428, Erro + "revisao_nao_informada")]
    [InlineData("sem-aspas", 400, "uniplus.selecao.precondicao_malformada")]
    [InlineData("\"7\"", 412, Erro + "desatualizado")]
    [InlineData("\"0\"", 422, Erro + "lista_de_conferencia_indisponivel")]
    public async Task Escolher_Recusada(string? ifMatch, int status, string codigo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (CenarioDasFormasDeEncaminhamento cenario, string conta) = await CriarAsync(cliente);

        using HttpResponseMessage resposta = await EscolherAsync(
            cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), Guid.CreateVersion7(), ifMatch);

        await ConferirRecusaAsync(resposta, status, codigo);
    }

    [Fact(DisplayName = "Quem só consulta as bancas recebe o não encontrado ao escolher a lista")]
    public async Task Escolher_SoComConsulta_NaoEncontrada()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        string conta = await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar);

        using HttpResponseMessage resposta = await EscolherAsync(
            cenario, conta, Rota(cenario, cenario.PrimeiraDocumental), Guid.CreateVersion7(), "\"0\"");

        await ConferirRecusaAsync(resposta, 404, "uniplus.selecao.banca.nao_encontrada");
    }

    private async Task<(CenarioDasFormasDeEncaminhamento Cenario, string Conta)> CriarAsync(HttpClient cliente)
    {
        CenarioDasFormasDeEncaminhamento cenario = await CenarioDasFormasDeEncaminhamento.CriarAsync(fixture, cliente);
        return (cenario, await cenario.ContaComAsync(PermissaoSelecao.BancasConsultar, PermissaoSelecao.BancasDesignar));
    }

    private static async Task<Guid> ListaNoCadastroAsync(CenarioDasFormasDeEncaminhamento cenario)
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar($"LISTA_{Guid.NewGuid():N}".ToUpperInvariant(), "Lista fictícia", null,
            [new("legivel", "Documento legível"), new("assinado", "Documento assinado")]).Value!;
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        contexto.Add(lista);
        await contexto.SaveChangesAsync();
        return lista.Id;
    }

    private static string Rota(CenarioDasFormasDeEncaminhamento cenario, Guid banca) =>
        $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.FaseId}/bancas/{banca}/lista-de-conferencia";

    private static Task<HttpResponseMessage> EscolherAsync(
        CenarioDasFormasDeEncaminhamento cenario, string conta, string rota, Guid lista, string? ifMatch) =>
        cenario.EnviarAsync(HttpMethod.Put, rota, conta, pedido =>
        {
            if (ifMatch is not null) pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
            pedido.Content = JsonContent.Create(new { listaDeConferenciaId = lista });
        });

    private static async Task<JsonElement> AnaliseAsync(CenarioDasFormasDeEncaminhamento cenario, string conta, Guid primeiraBanca)
    {
        using HttpResponseMessage lista = await cenario.ConsultarAsync(cenario.RotaDaLista, conta);
        return (await CorpoAsync(lista)).GetProperty("analises").EnumerateArray()
            .Single(analise => analise.GetProperty("bancaDeclaradaId").GetGuid() == primeiraBanca);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, int status, string codigo)
    {
        JsonElement corpo = await CorpoAsync(resposta);
        ((int)resposta.StatusCode).Should().Be(status, corpo.GetRawText());
        corpo.GetProperty("code").GetString().Should().Be(codigo);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
