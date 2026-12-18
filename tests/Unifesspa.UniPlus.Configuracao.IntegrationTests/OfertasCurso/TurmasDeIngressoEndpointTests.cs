namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso.ApoioDosEndpointsDeOfertaCurso;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class TurmasDeIngressoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact]
    public async Task Criar_PeriodoInvalidoESomaExcedida_DevolveTodasAsRecusas()
    {
        var apoio = new ApoioDosEndpointsDeOfertaCurso(fixture);
        DependenciasDaOferta dependencias = await apoio.SemearDependenciasAsync("turmas-erros");
        using HttpClient client = fixture.Factory.CreateClient();
        Guid ofertaId = await CriarOfertaAsync(client, CorpoOfertaCom(dependencias, ("vagasAnuaisAutorizadas", 30)));
        using HttpResponseMessage criada = await EnviarTurmaAsync(client, ofertaId, Corpo(1, 2, 15));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());

        using HttpResponseMessage resposta = await EnviarTurmaAsync(client, ofertaId, Corpo(100, 5, 16));
        await ConferirRecusasAsync(resposta);
    }

    [Fact]
    public async Task Criar_CampoInvalidoEConflitos_AcumulaNaOrdemComStatusDaPrimeiraRecusa()
    {
        var apoio = new ApoioDosEndpointsDeOfertaCurso(fixture);
        DependenciasDaOferta dependencias = await apoio.SemearDependenciasAsync("turmas-precedencia");
        using HttpClient client = fixture.Factory.CreateClient();
        Guid ofertaId = await CriarOfertaAsync(client, CorpoOfertaCom(dependencias, ("vagasAnuaisAutorizadas", 30)));
        using HttpResponseMessage criada = await EnviarTurmaAsync(client, ofertaId, Corpo(1, 2, 30));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        object corpo = new { numero = 1, nome = "Primeira entrada", anoDeIngresso = 2027, periodoDeIngresso = 2, totalDeVagas = 1, identificadorDoCurriculoNoSistemaAcademico = new string('X', 51) };

        using HttpResponseMessage resposta = await EnviarTurmaAsync(client, ofertaId, corpo);

        await ConferirPrecedenciaAsync(resposta);
    }

    private static async Task ConferirPrecedenciaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.configuracao.turma_de_ingresso.curriculo_invalido");
        problema.RootElement.GetProperty("detail").GetString().Should().Be("Informe no máximo 50 caracteres.");
        JsonElement.ArrayEnumerator erros = problema.RootElement.GetProperty("errors").EnumerateArray();
        erros.Select(e => e.GetProperty("field").GetString()).Should().Equal("identificadorDoCurriculoNoSistemaAcademico", "totalDeVagas", "numero", "nome");
        erros.Select(e => e.GetProperty("code").GetString()).Should().Equal("uniplus.configuracao.turma_de_ingresso.curriculo_invalido", "uniplus.configuracao.turma_de_ingresso.vagas_do_ano_acima_das_autorizadas", "uniplus.configuracao.turma_de_ingresso.numero_ja_em_uso_no_ano", "uniplus.configuracao.turma_de_ingresso.nome_ja_em_uso_no_periodo");
    }

    [Fact]
    public async Task Criar_ListarEExcluir_ReutilizaNumeroENome()
    {
        var apoio = new ApoioDosEndpointsDeOfertaCurso(fixture);
        DependenciasDaOferta dependencias = await apoio.SemearDependenciasAsync("turmas-ciclo");
        using HttpClient client = fixture.Factory.CreateClient();
        Guid ofertaId = await CriarOfertaAsync(client, CorpoOferta(dependencias));
        using HttpResponseMessage criada = await EnviarTurmaAsync(client, ofertaId, Corpo(1, 2, 15));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        Guid turmaId = await criada.Content.ReadFromJsonAsync<Guid>();
        await ConferirLeituraEExclusaoAsync(client, ofertaId, turmaId);
        using HttpResponseMessage repetida = await EnviarTurmaAsync(client, ofertaId, Corpo(1, 2, 15));
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AlterarTurma_AtualizaLeituraPublica()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid ofertaId, Guid turmaId) = await CriarOfertaComTurmaAsync(client);

        using HttpResponseMessage alterada = await AlterarTurmaAsync(client, ofertaId, turmaId, Corpo(2, 4, 20));
        alterada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using JsonDocument lida = JsonDocument.Parse(await client.GetStringAsync(new Uri($"/api/configuracao/ofertas-curso/{ofertaId}/turmas/{turmaId}", UriKind.Relative)));
        lida.RootElement.GetProperty("numero").GetInt32().Should().Be(2);
        lida.RootElement.GetProperty("_links").GetProperty("self").GetString().Should().EndWith($"/turmas/{turmaId}");
    }

    [Fact]
    public async Task Criar_NomeComSomenteMarcaDeAcentuacao_AceitaNomeNaoVazio()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid ofertaId, _) = await CriarOfertaComTurmaAsync(client);
        object corpo = new { numero = 2, nome = "\u0301", anoDeIngresso = 2027, periodoDeIngresso = 2, totalDeVagas = 1, identificadorDoCurriculoNoSistemaAcademico = "curriculo" };

        using HttpResponseMessage resposta = await EnviarTurmaAsync(client, ofertaId, corpo);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExcluirOferta_ConsultasDeTurmasRetornamOfertaAusente()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid ofertaId, Guid turmaId) = await CriarOfertaComTurmaAsync(client);
        using HttpResponseMessage exclusao = await EnviarDeleteAdmin(client, ofertaId);
        exclusao.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage lista = await client.GetAsync(new Uri($"/api/configuracao/ofertas-curso/{ofertaId}/turmas", UriKind.Relative));
        using HttpResponseMessage detalhe = await client.GetAsync(new Uri($"/api/configuracao/ofertas-curso/{ofertaId}/turmas/{turmaId}", UriKind.Relative));

        lista.StatusCode.Should().Be(HttpStatusCode.NotFound);
        detalhe.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ConferirTurmaPreservadaAsync(turmaId);
    }

    [Fact]
    public async Task ExcluirOferta_EscritasDeTurmasRetornamOfertaAusente()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        (Guid ofertaId, Guid turmaId) = await CriarOfertaComTurmaAsync(client);
        using HttpResponseMessage exclusao = await EnviarDeleteAdmin(client, ofertaId);
        exclusao.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage criar = await EnviarTurmaAsync(client, ofertaId, Corpo(2, 2, 10));
        using HttpResponseMessage alterar = await AlterarTurmaAsync(client, ofertaId, turmaId, Corpo(1, 2, 10));
        using HttpRequestMessage pedido = NovoDeleteAdmin($"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas/{turmaId}");
        using HttpResponseMessage excluir = await client.SendAsync(pedido);
        new[] { criar.StatusCode, alterar.StatusCode, excluir.StatusCode }.Should().OnlyContain(s => s == HttpStatusCode.NotFound);
    }

    private async Task ConferirTurmaPreservadaAsync(Guid turmaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<TurmaDeIngresso>().AnyAsync(t => t.Id == turmaId)).Should().BeTrue();
    }

    private async Task<(Guid OfertaId, Guid TurmaId)> CriarOfertaComTurmaAsync(HttpClient client)
    {
        var apoio = new ApoioDosEndpointsDeOfertaCurso(fixture);
        DependenciasDaOferta dependencias = await apoio.SemearDependenciasAsync("turmas-alteracao");
        Guid ofertaId = await CriarOfertaAsync(client, CorpoOferta(dependencias));
        using HttpResponseMessage criada = await EnviarTurmaAsync(client, ofertaId, Corpo(1, 2, 15));
        criada.StatusCode.Should().Be(HttpStatusCode.Created, await criada.Content.ReadAsStringAsync());
        return (ofertaId, await criada.Content.ReadFromJsonAsync<Guid>());
    }

    private static async Task<HttpResponseMessage> AlterarTurmaAsync(HttpClient client, Guid ofertaId, Guid turmaId, object corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas/{turmaId}", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(corpo);
        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task Escrita_SemLogin_Retorna401(string metodo)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = PedidoDeEscrita(metodo);

        using HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static HttpRequestMessage PedidoDeEscrita(string metodo)
    {
        Guid ofertaId = Guid.NewGuid();
        string caminho = $"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas";
        if (metodo != "POST")
            caminho += $"/{Guid.NewGuid()}";
        HttpRequestMessage request = new(new HttpMethod(metodo), new Uri(caminho, UriKind.Relative));
        if (metodo != "DELETE")
        {
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            request.Content = JsonContent.Create(Corpo(1, 2, 10));
        }
        return request;
    }

    private static async Task ConferirRecusasAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString())
            .Should().Equal("numero", "periodoDeIngresso", "totalDeVagas");
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("code").GetString()).Should().Equal(
            "uniplus.configuracao.turma_de_ingresso.numero_fora_do_intervalo",
            "uniplus.configuracao.turma_de_ingresso.periodo_de_ingresso_fora_do_calendario",
            "uniplus.configuracao.turma_de_ingresso.vagas_do_ano_acima_das_autorizadas");
    }

    private async Task ConferirLeituraEExclusaoAsync(HttpClient client, Guid ofertaId, Guid turmaId)
    {
        using HttpResponseMessage leitura = await client.GetAsync(new Uri($"/api/configuracao/ofertas-curso/{ofertaId}/turmas", UriKind.Relative));
        leitura.StatusCode.Should().Be(HttpStatusCode.OK);
        using HttpRequestMessage excluir = NovoDeleteAdmin($"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas/{turmaId}");
        using HttpResponseMessage excluida = await client.SendAsync(excluir);
        excluida.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using JsonDocument depois = JsonDocument.Parse(await client.GetStringAsync(new Uri($"/api/configuracao/ofertas-curso/{ofertaId}/turmas", UriKind.Relative)));
        depois.RootElement.GetArrayLength().Should().Be(0);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<TurmaDeIngresso>().AnyAsync(t => t.Id == turmaId)).Should().BeFalse();
    }

    private static object Corpo(int numero, int periodo, int vagas) => new
    {
        numero,
        nome = "Primeira entrada",
        anoDeIngresso = 2027,
        periodoDeIngresso = periodo,
        totalDeVagas = vagas,
        identificadorDoCurriculoNoSistemaAcademico = "curriculo",
    };

    private static async Task<HttpResponseMessage> EnviarTurmaAsync(HttpClient client, Guid ofertaId, object corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri($"/api/configuracao/admin/ofertas-curso/{ofertaId}/turmas", UriKind.Relative));
        request.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        request.Headers.Add(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        request.Content = JsonContent.Create(corpo);
        return await client.SendAsync(request);
    }
}
