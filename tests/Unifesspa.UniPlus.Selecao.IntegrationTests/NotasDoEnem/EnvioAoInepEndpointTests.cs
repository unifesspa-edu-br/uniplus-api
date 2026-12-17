namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ProcessoDoEnemPublicadoDeTeste;

/// <summary>
/// O envio ao INEP pela API, sobre um certame publicado de verdade, registra as partes sem expor CPFs.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class EnvioAoInepEndpointTests
{
    private static readonly SemaphoreSlim Trava = new(1, 1);
    private static Publicado? _publicado;

    private readonly CascadingFixture _fixture;

    public EnvioAoInepEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    private async Task<Publicado> PublicadoAsync()
    {
        await Trava.WaitAsync();
        try
        {
            return _publicado ??= await SemearEPublicarAsync(_fixture);
        }
        finally
        {
            Trava.Release();
        }
    }

    private static string Base(Publicado p, string edicao = Edicao) =>
        $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{p.EtapaDoEnemId}/edicoes-do-enem/{edicao}/envios-ao-inep";

    private static HttpRequestMessage Requisicao(HttpMethod metodo, string url, string? papel = "plataforma-admin", object? corpo = null)
    {
        HttpRequestMessage request = new(metodo, new Uri(url, UriKind.Relative));
        if (metodo == HttpMethod.Post)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        }
        if (corpo is not null)
        {
            request.Content = JsonContent.Create(corpo);
        }

        Autenticar(request, papel);
        return request;
    }

    private static void Autenticar(HttpRequestMessage request, string? papel)
    {
        if (papel is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, papel);
        }
    }

    private async Task InscreverAsync(Publicado p, PersonasDeTeste.PessoaFicticia pessoa, SituacaoInscricao situacao, string? edicao)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        await InscricoesDoEnemDeTeste.NovaInscricaoAsync(
            scope.ServiceProvider.GetRequiredService<UniPlusDbContext>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>(),
            new(p.ProcessoId, pessoa, situacao, edicao));
    }

    [Fact(DisplayName = "sem token é 401 e o administrador da plataforma sem concessão é 404")]
    public async Task Gerar_SemAutorizacao_Recusa()
    {
        Publicado p = await PublicadoAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        object corpo = new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" };

        using HttpRequestMessage semToken = Requisicao(HttpMethod.Post, Base(p), papel: null, corpo);
        using HttpRequestMessage semConcessao = Requisicao(HttpMethod.Post, Base(p), papel: "plataforma-admin", corpo);
        semConcessao.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "diogo.souza");

        (await client.SendAsync(semToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.SendAsync(semConcessao)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "registra o envio com partes e sem CPFs")]
    public async Task Gerar_DevolveEnvioEHistoricoSemCpf()
    {
        Publicado p = await PublicadoAsync();
        IReadOnlyList<PersonasDeTeste.PessoaFicticia> pessoas = PersonasDeTeste.Candidatas;
        await InscreverAsync(p, pessoas[0], SituacaoInscricao.Enviada, Edicao);
        await InscreverAsync(p, pessoas[1], SituacaoInscricao.Enviada, Edicao);
        await InscreverAsync(p, pessoas[2], SituacaoInscricao.Rascunho, Edicao);
        await InscreverAsync(p, pessoas[3], SituacaoInscricao.Cancelada, Edicao);
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpRequestMessage gerar = Requisicao(HttpMethod.Post, Base(p), corpo: new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" });
        HttpResponseMessage resposta = await client.SendAsync(gerar);

        await ConferirEnvioAsync(resposta, pessoas);
        await ConferirHistoricoAsync(client, p, pessoas);
    }

    [Fact(DisplayName = "o envio gravado leva a fase, a versão da configuração e a banca do ato autorizado")]
    public async Task Gerar_GravaAOrigemDoAtoAutorizado()
    {
        Publicado p = await SemearEPublicarAsync(_fixture);
        await InscreverAsync(p, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao);
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpRequestMessage gerar = Requisicao(HttpMethod.Post, Base(p), corpo: new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" });
        using HttpResponseMessage resposta = await client.SendAsync(gerar);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        await ConferirOrigemGravadaAsync(p, doc.RootElement.GetProperty("id").GetGuid());
    }

    private async Task ConferirOrigemGravadaAsync(Publicado p, Guid envioId)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        OrigemDoAtoDaBanca esperada = (await AtoDaBancaAsync(scope.ServiceProvider, p.ProcessoId)).Origem;
        GeracaoDeEnvioAoInep gravada = await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .Set<GeracaoDeEnvioAoInep>().AsNoTracking().SingleAsync(g => g.Id == envioId);
        gravada.Origem.Should().Be(esperada);
    }

    private static async Task ConferirEnvioAsync(HttpResponseMessage resposta, IReadOnlyList<PersonasDeTeste.PessoaFicticia> pessoas)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        string corpo = await resposta.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(corpo);
        doc.RootElement.GetProperty("partes")[0].GetProperty("totalDeCpfs").GetInt32().Should().Be(2);
        doc.RootElement.GetProperty("partesRecebidas").GetInt32().Should().Be(0);
        doc.RootElement.GetProperty("partes")[0].GetProperty("recebimentos").GetArrayLength().Should().Be(0);
        resposta.Headers.Location!.ToString().Should().EndWith(doc.RootElement.GetProperty("id").GetString());
        corpo.Should().NotContain(pessoas[0].Cpf).And.NotContain(pessoas[1].Cpf);
    }

    private static async Task ConferirHistoricoAsync(HttpClient client, Publicado p, IReadOnlyList<PersonasDeTeste.PessoaFicticia> pessoas)
    {
        using HttpRequestMessage historico = Requisicao(HttpMethod.Get, Base(p));
        HttpResponseMessage lista = await client.SendAsync(historico);
        lista.StatusCode.Should().Be(HttpStatusCode.OK);
        string corpo = await lista.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(corpo);
        doc.RootElement[0].GetProperty("totalDeCpfs").GetInt32().Should().Be(2);
        doc.RootElement[0].GetProperty("leiauteCodigo").GetString().Should().Be("INEP_ENEM_ENVIO");
        doc.RootElement[0].GetProperty("geradoPorNome").GetString().Should().Be("Test User");
        doc.RootElement[0].GetProperty("totalDePartes").GetInt32().Should().Be(1);
        doc.RootElement[0].GetProperty("partesRecebidas").GetInt32().Should().Be(0);
        corpo.Should().NotContain(pessoas[0].Cpf).And.NotContain(pessoas[1].Cpf);
    }

    [Fact]
    public async Task Gerar_SemChave_Recusa()
    {
        Publicado p = await SemearEPublicarAsync(_fixture);
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(HttpMethod.Post, Base(p), corpo: new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" });
        request.Headers.Remove("Idempotency-Key");
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Gerar_MesmaChave_ReproduzRespostaEGravaUmaVez()
    {
        Publicado p = await SemearEPublicarAsync(_fixture);
        await InscreverAsync(p, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao);
        using HttpClient client = _fixture.Factory.CreateClient();
        object corpo = new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" };
        using HttpRequestMessage primeira = Requisicao(HttpMethod.Post, Base(p), corpo: corpo);
        using HttpRequestMessage segunda = Requisicao(HttpMethod.Post, Base(p), corpo: corpo);
        segunda.Headers.Remove("Idempotency-Key");
        segunda.Headers.TryAddWithoutValidation("Idempotency-Key", primeira.Headers.GetValues("Idempotency-Key"));
        primeira.Headers.Accept.ParseAdd("application/vnd.uniplus.envio-ao-inep.v1+json");
        segunda.Headers.Accept.ParseAdd("application/vnd.uniplus.envio-ao-inep.v1+json");
        using HttpResponseMessage resposta = await client.SendAsync(primeira);
        using HttpResponseMessage repetida = await client.SendAsync(segunda);
        await ConferirRepeticaoAsync(client, p, resposta, repetida);
    }

    private static async Task ConferirRepeticaoAsync(HttpClient client, Publicado p, HttpResponseMessage resposta, HttpResponseMessage repetida)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        repetida.Headers.Location.Should().Be(resposta.Headers.Location);
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.envio-ao-inep.v1+json");
        repetida.Content.Headers.ContentType!.ToString().Should().Be(resposta.Content.Headers.ContentType.ToString());
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await resposta.Content.ReadAsStringAsync());
        using HttpRequestMessage historico = Requisicao(HttpMethod.Get, Base(p));
        using JsonDocument doc = JsonDocument.Parse(await (await client.SendAsync(historico)).Content.ReadAsStringAsync());
        doc.RootElement.GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "com as inscrições abertas o envio é 422 e nenhuma geração é registrada")]
    public async Task Gerar_InscricoesAbertas_Recusa()
    {
        Publicado p = await SemearEPublicarAsync(_fixture, new DateTimeOffset(2099, 12, 20, 15, 0, 0, TimeSpan.Zero));
        await InscreverAsync(p, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao);
        using HttpClient client = _fixture.Factory.CreateClient();

        using HttpRequestMessage gerar = Requisicao(HttpMethod.Post, Base(p), corpo: new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" });
        HttpResponseMessage resposta = await client.SendAsync(gerar);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.inscricoes_em_andamento");
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("20/12/2099 às 12h00");
        using HttpRequestMessage historico = Requisicao(HttpMethod.Get, Base(p));
        using JsonDocument doc = JsonDocument.Parse(await (await client.SendAsync(historico)).Content.ReadAsStringAsync());
        doc.RootElement.GetArrayLength().Should().Be(0);
    }

    // A edição que nenhuma banca consulta e a etapa de outro processo não resolvem a banca, e o acesso é decidido antes de ler a
    // configuração: quem não tem acesso à banca não deve saber o que o processo configura, então a resposta é a do processo inexistente.
    [Fact(DisplayName = "edição que nenhuma banca consulta e etapa de outro processo respondem 404 como processo inexistente, sem revelar a configuração; leiaute de retorno no envio é 422")]
    public async Task Gerar_EscopoSemBancaResolvida_RespondeComoProcessoInexistente()
    {
        Publicado p = await PublicadoAsync();
        using HttpClient client = _fixture.Factory.CreateClient();
        object corpo = new { leiauteCodigo = "INEP_ENEM_ENVIO", leiauteVersao = "v1" };

        using HttpRequestMessage edicao = Requisicao(HttpMethod.Post, Base(p, "2024"), corpo: corpo);
        using HttpRequestMessage leiaute = Requisicao(HttpMethod.Post, Base(p), corpo: new { leiauteCodigo = "INEP_ENEM_RETORNO", leiauteVersao = "v1" });
        using HttpRequestMessage etapa = Requisicao(
            HttpMethod.Post, $"/api/selecao/processos-seletivos/{p.ProcessoId}/etapas/{Guid.CreateVersion7()}/edicoes-do-enem/{Edicao}/envios-ao-inep", corpo: corpo);

        await ConferirRecusaAsync(client, edicao, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        await ConferirRecusaAsync(client, leiaute, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.notas_do_enem.leiaute_indisponivel");
        await ConferirRecusaAsync(client, etapa, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
    }

    private static async Task ConferirRecusaAsync(HttpClient client, HttpRequestMessage requisicao, HttpStatusCode status, string codigo)
    {
        HttpResponseMessage resposta = await client.SendAsync(requisicao);
        resposta.StatusCode.Should().Be(status);
        (await CodigoAsync(resposta)).Should().Be(codigo);
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("code").GetString();
    }
    [Fact]
    public async Task Obter_EnvioExistente_DevolvePartesSemCpf()
    {
        Publicado publicado = await SemearEPublicarAsync(_fixture);
        Guid envio = await RegistrarEnvioAsync(publicado);
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage requisicao = Requisicao(HttpMethod.Get, $"{Base(publicado)}/{envio}");
        requisicao.Headers.Accept.ParseAdd("application/vnd.uniplus.envio-ao-inep.v1+json");
        using HttpResponseMessage resposta = await client.SendAsync(requisicao);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.envio-ao-inep.v1+json");
        string corpo = await resposta.Content.ReadAsStringAsync();
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetProperty("partes")[0].GetProperty("totalDeCpfs").GetInt32().Should().Be(1);
        documento.RootElement.GetProperty("partesRecebidas").GetInt32().Should().Be(0);
        documento.RootElement.GetProperty("partes")[0].GetProperty("recebimentos").GetArrayLength().Should().Be(0);
        corpo.Should().NotContain(PersonasDeTeste.Candidatas[0].Cpf);
    }

    [Fact]
    public async Task Obter_EnvioDeOutraEdicaoOuInexistente_Recusa()
    {
        Publicado publicado = await SemearEPublicarAsync(_fixture);
        Guid envioDeOutraEdicao = await RegistrarEnvioAsync(publicado, "2026");
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage outraEdicao = Requisicao(HttpMethod.Get, $"{Base(publicado)}/{envioDeOutraEdicao}");
        using HttpRequestMessage inexistente = Requisicao(HttpMethod.Get, $"{Base(publicado)}/{Guid.NewGuid()}");
        const string codigo = "uniplus.selecao.notas_do_enem.envio_ao_inep_nao_encontrado";
        await ConferirRecusaAsync(client, outraEdicao, HttpStatusCode.NotFound, codigo);
        await ConferirRecusaAsync(client, inexistente, HttpStatusCode.NotFound, codigo);
    }

    private async Task<Guid> RegistrarEnvioAsync(Publicado publicado, string edicaoDoEnvio = Edicao)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(contexto,
            scope.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(),
            scope.ServiceProvider.GetRequiredService<IUniPlusBlindIndexService>(),
            new(publicado.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao));
        OrigemDoAtoDaBanca origem = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(scope.ServiceProvider, publicado.ProcessoId)).Origem;
        GeracaoDeEnvioAoInep geracao = GeracaoDeEnvioAoInep.Registrar(new(publicado.ProcessoId, publicado.EtapaDoEnemId, edicaoDoEnvio), origem,
            "INEP_ENEM_ENVIO", "v1", new string('a', 64), new("conta-ficticia", null, DateTimeOffset.UnixEpoch), [inscricao]);
        contexto.GeracoesDeEnvioAoInep.Add(geracao);
        await contexto.SaveChangesAsync();
        return geracao.Id;
    }

}
