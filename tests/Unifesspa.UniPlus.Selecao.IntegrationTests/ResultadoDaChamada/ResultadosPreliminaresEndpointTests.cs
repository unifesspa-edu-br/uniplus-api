namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>
/// A lista dos resultados preliminares por chamada no host real: quem não publica em nenhuma fase recebe o mesmo 404 do processo que não
/// existe, e quem publica só vê as chamadas que existem.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadosPreliminaresEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;

    public async Task InitializeAsync() => _host = await CriarAsync(fixture);

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "Quem publica na unidade da fase recebe cada chamada com a fase, o resultado, o ciclo e a situação, sem cache")]
    public async Task Get_ComPermissaoNaFase_200()
    {
        Chamada chamada = await ChamarAsync(1);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.resultados-preliminares-do-processo.v1+json");
        JsonElement item = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Should().ContainSingle().Subject;
        item.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo("faseId", "faseNome", "chamadaId", "chamadaNumero", "ciclo", "produto", "situacao");
        ConferirItem(item, chamada);
    }

    [Fact(DisplayName = "Sem permissão na unidade da fase, a resposta é a mesma do processo que não existe")]
    public async Task Get_SemPermissaoNaFase_Mesmo404DoProcessoInexistente()
    {
        await ChamarAsync(1);

        using HttpResponseMessage semPermissao = await ListarAsync(PublicaSoNaDona);
        using HttpResponseMessage inexistente = await ListarAsync(PublicaNoCga, Guid.CreateVersion7());

        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        semPermissao.Headers.CacheControl!.NoStore.Should().BeTrue();
        (string? Codigo, string? Titulo, string? Detalhe) recusa = await RecusaAsync(semPermissao);
        recusa.Codigo.Should().Be(NaoEncontrado);
        (await RecusaAsync(inexistente)).Should().Be(recusa);
    }

    [Fact(DisplayName = "A recusa entra no registro de acesso com cada fase do processo, uma vez por fase")]
    public async Task Get_SemPermissao_RegistroDeCadaFase()
    {
        using HttpResponseMessage resposta = await ListarAsync(PublicaSoNaDona);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Guid[] fases = [.. _host.Processo.CronogramaFases.Where(static fase => fase.UnidadeResponsavel is not null)
            .OrderBy(static fase => fase.Ordem).Select(static fase => fase.Id)];
        fases.Should().HaveCountGreaterThan(1);
        IReadOnlyList<RegistroDecisaoAcesso> registros = _host.RegistrosDeAcesso();
        string publicar = PermissaoSelecao.DocumentosDaFasePublicar.Codigo;
        registros.Should().OnlyContain(registro => !registro.Permitido && registro.AtorContaId == PublicaSoNaDona
            && registro.Permissao == publicar);
        registros.Select(static registro => registro.ResourceId!.Value).Should().Equal(fases);
    }

    [Fact(DisplayName = "Quem publica na fase e está inscrito no processo recebe 403")]
    public async Task Get_InscritoNoProcesso_403()
    {
        await _host.InscreverAsync(PublicaNoCga);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Sem autenticação, 401")]
    public async Task Get_SemToken_401()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(Rota(_host.Processo.Id), UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A chamada excluída não aparece na lista")]
    public async Task Get_ChamadaExcluida_ForaDaLista()
    {
        await ChamarAsync(1, excluida: true);
        Chamada segunda = await ChamarAsync(2);

        using HttpResponseMessage resposta = await ListarAsync(PublicaNoCga);

        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()
            .Select(static item => item.GetProperty("chamadaId").GetGuid()).Should().Equal(segunda.Id);
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa responde 503")]
    public async Task Get_RegistroIndisponivel_503()
    {
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _host.HostSemRegistroDeAcesso();
        using HttpClient cliente = comFalha.CreateClient();

        using HttpResponseMessage resposta = await ListarAsync(cliente, PublicaSoNaDona, _host.Processo.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact(DisplayName = "O número de consultas ao banco é o mesmo com uma ou com três chamadas")]
    public async Task Get_MaisChamadas_MesmoNumeroDeConsultas()
    {
        ContadorDeConsultas contador = new();
        await using WebApplicationFactory<HostAssemblyMarker> comContador = _host.HostComContador(contador);
        using HttpClient cliente = comContador.CreateClient();
        await ChamarAsync(1);
        // O primeiro pedido prepara o que o host guarda em memória; só os seguintes se comparam.
        await ContarAsync(cliente, contador, chamadas: 1);
        int comUma = await ContarAsync(cliente, contador, chamadas: 1);
        await ChamarAsync(2);
        await ChamarAsync(3);

        int comTres = await ContarAsync(cliente, contador, chamadas: 3);

        comUma.Should().BePositive();
        comTres.Should().Be(comUma);
    }

    private async Task<int> ContarAsync(HttpClient cliente, ContadorDeConsultas contador, int chamadas)
    {
        int antes = contador.Consultas;
        using HttpResponseMessage resposta = await ListarAsync(cliente, PublicaNoCga, _host.Processo.Id);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().Should().Be(chamadas);
        return contador.Consultas - antes;
    }

    private void ConferirItem(JsonElement item, Chamada chamada)
    {
        FaseCronograma fase = _host.Fase;
        item.GetProperty("faseId").GetGuid().Should().Be(fase.Id);
        item.GetProperty("faseNome").GetString().Should().Be("Habilitação");
        item.GetProperty("chamadaId").GetGuid().Should().Be(chamada.Id);
        item.GetProperty("chamadaNumero").GetInt32().Should().Be(1);
        item.GetProperty("ciclo").GetInt32().Should().Be(1);
        JsonElement produto = item.GetProperty("produto");
        produto.GetProperty("produtoId").GetGuid().Should().Be(_host.Preliminar.Id);
        produto.GetProperty("nome").GetString().Should().Be($"Nome de {ProcessoComResultadoConsolidadoDeTeste.Ato}");
        item.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("EM_AVALIACAO");
        item.GetProperty("situacao").GetProperty("rotulo").GetString().Should().Be("Em avaliação");
    }

    private Task<Chamada> ChamarAsync(int numero, bool excluida = false) =>
        _host.NoBancoAsync(db => ProcessoComResultadoConsolidadoDeTeste.ChamarAsync(db, _host.Processo.Id, numero, excluida));

    private Task<HttpResponseMessage> ListarAsync(string conta, Guid? processoId = null) =>
        _host.ObterAsync(conta, Rota(processoId ?? _host.Processo.Id));

    private static Task<HttpResponseMessage> ListarAsync(HttpClient cliente, string conta, Guid processoId) =>
        ObterAsync(cliente, conta, Rota(processoId));

    private static string Rota(Guid processoId) => $"/api/selecao/processos-seletivos/{processoId}/resultados-preliminares";
}
