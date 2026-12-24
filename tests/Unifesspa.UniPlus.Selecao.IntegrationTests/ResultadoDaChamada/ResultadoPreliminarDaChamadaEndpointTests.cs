namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>
/// A conferência do resultado preliminar de uma chamada no host real: só quantidades, a mesma recusa para tudo o que não se encontra ou não
/// se pode ver, e o mesmo número de consultas com qualquer número de pessoas.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoPreliminarDaChamadaEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;

    public async Task InitializeAsync() => _host = await CriarAsync(fixture);

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "Quem publica na unidade da fase recebe as contagens da chamada, sem cache e sem nenhum dado de pessoa")]
    public async Task Get_ComPermissaoNaFase_200()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarComUmEnvioAsync(numero: 1, pessoas: 2);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, _host.Rota(convocados.Chamada.Id));

        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.resultado-preliminar-da-chamada.v1+json");
        JsonElement corpo = JsonSerializer.Deserialize<JsonElement>(texto);
        corpo.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            "chamadaId", "chamadaNumero", "faseNome", "ciclo", "fimDoEnvio", "produto", "politicaDeDivulgacao", "bancas", "totalDePessoas",
            "semEnvio", "contaPodeVerPessoas", "prazoPrevisto");
        ConferirContagens(corpo);
        texto.Should().NotContainAny(convocados.Pessoas.SelectMany(static pessoa => new[] { pessoa.NumeroInscricao, pessoa.InscricaoId.ToString() }));
    }

    [Fact(DisplayName = "Sem permissão, fase, chamada ou produto inexistente e chamada excluída dão a mesma recusa")]
    public async Task Get_NaoEncontradoOuSemPermissao_Mesmo404()
    {
        Chamada chamada = await ChamarAsync(1);
        Chamada excluida = await ChamarAsync(2, excluida: true);
        using HttpResponseMessage semPermissao = await _host.ObterAsync(PublicaSoNaDona, _host.Rota(chamada.Id));
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        semPermissao.Headers.CacheControl!.NoStore.Should().BeTrue();
        (string? Codigo, string? Titulo, string? Detalhe) esperada = await RecusaAsync(semPermissao);
        esperada.Codigo.Should().Be(NaoEncontrado);

        await ConferirMesmaRecusaAsync(esperada,
            _host.Rota(Guid.CreateVersion7()), _host.Rota(excluida.Id), _host.Rota(chamada.Id, faseId: Guid.CreateVersion7()),
            _host.Rota(chamada.Id, faseId: _host.Processo.CronogramaFases.First(static fase => !fase.OrganizadaEmChamadas).Id),
            _host.Rota(chamada.Id, produtoId: Guid.CreateVersion7()), _host.Rota(chamada.Id, processoId: Guid.CreateVersion7()));
    }

    private async Task ConferirMesmaRecusaAsync((string? Codigo, string? Titulo, string? Detalhe) esperada, params string[] rotas)
    {
        foreach (string rota in rotas)
        {
            using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, rota);
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, rota);
            (await RecusaAsync(resposta)).Should().Be(esperada, rota);
        }
    }

    [Fact(DisplayName = "Quem publica na fase e está inscrito no processo recebe 403")]
    public async Task Get_InscritoNoProcesso_403()
    {
        Chamada chamada = await ChamarAsync(1);
        await _host.InscreverAsync(PublicaNoCga);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, _host.Rota(chamada.Id));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Sem autenticação, 401")]
    public async Task Get_SemToken_401()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(_host.Rota(Guid.CreateVersion7()), UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "O número de consultas ao banco é o mesmo com uma ou com cinco pessoas convocadas")]
    public async Task Get_MaisPessoas_MesmoNumeroDeConsultas()
    {
        ContadorDeConsultas contador = new();
        await using WebApplicationFactory<HostAssemblyMarker> comContador = _host.HostComContador(contador);
        using HttpClient cliente = comContador.CreateClient();
        ConvocadosDaChamadaDeTeste umaPessoa = await ConvocarComUmEnvioAsync(numero: 1, pessoas: 1);
        ConvocadosDaChamadaDeTeste cincoPessoas = await ConvocarComUmEnvioAsync(numero: 2, pessoas: 5);
        // O primeiro pedido prepara o que o host guarda em memória; só os seguintes se comparam.
        await ContarAsync(cliente, contador, umaPessoa.Chamada, pessoas: 1);

        int comUma = await ContarAsync(cliente, contador, umaPessoa.Chamada, pessoas: 1);
        int comCinco = await ContarAsync(cliente, contador, cincoPessoas.Chamada, pessoas: 5);

        comUma.Should().BePositive();
        comCinco.Should().Be(comUma);
    }

    private async Task<int> ContarAsync(HttpClient cliente, ContadorDeConsultas contador, Chamada chamada, int pessoas)
    {
        int antes = contador.Consultas;
        using HttpResponseMessage resposta = await ObterAsync(cliente, PublicaNoCga, _host.Rota(chamada.Id));
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalDePessoas").GetInt32().Should().Be(pessoas);
        return contador.Consultas - antes;
    }

    private void ConferirContagens(JsonElement corpo)
    {
        corpo.GetProperty("totalDePessoas").GetInt32().Should().Be(2);
        corpo.GetProperty("semEnvio").GetInt32().Should().Be(1);
        corpo.GetProperty("contaPodeVerPessoas").GetBoolean().Should().BeFalse();
        corpo.GetProperty("politicaDeDivulgacao").GetProperty("numeroDaVersao").GetInt32().Should().Be(1);
        JsonElement banca = corpo.GetProperty("bancas").EnumerateArray().Should().ContainSingle().Subject;
        banca.GetProperty("bancaId").GetGuid().Should().Be(BancaDocumental);
        banca.GetProperty("total").GetInt32().Should().Be(1);
        banca.GetProperty("concluidas").GetInt32().Should().Be(0);
        banca.GetProperty("faltam").GetInt32().Should().Be(1);
    }

    private Guid BancaDocumental => _host.Fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental).Id;

    private Task<ConvocadosDaChamadaDeTeste> ConvocarComUmEnvioAsync(int numero, int pessoas) => _host.NoBancoAsync(async db =>
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, numero, pessoas);
        await convocados.EnviarAsync(convocados.Pessoas[0]);
        await convocados.EncaminharAsync(convocados.Pessoas[0], BancaDocumental);
        return convocados;
    });

    private Task<Chamada> ChamarAsync(int numero, bool excluida = false) =>
        _host.NoBancoAsync(db => ProcessoComResultadoConsolidadoDeTeste.ChamarAsync(db, _host.Processo.Id, numero, excluida));
}
