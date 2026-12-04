namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class AceitesNoUsoNoHostTests(MonolitoDaInstalacaoFixture fixture) : TermoNoHostTestBase(fixture)
{
    private const string Pendencias = "/api/autorizacao/aceites-pendentes";
    private const string Midia = "application/vnd.uniplus.aceite-pendente.v1+json";

    [Fact]
    public async Task Aceitar_Pendencia_LiberaAcessoERepeteResposta()
    {
        Guid concessao = await ConcederAsync();
        using HttpClient pessoa = Cliente(Betina);
        await AceitesNoHostDeTeste.ConferirBloqueioAsync(await pessoa.GetAsync("/api/autorizacao/concessoes"));
        JsonElement pendencia = (await ListarAsync(pessoa)).EnumerateArray().Single();
        pendencia.GetProperty("perfis")[0].GetProperty("concessaoId").GetGuid().Should().Be(concessao);
        await ConferirPerfilAsync(pessoa, concessao, true);
        await ConferirRepeticaoAsync(pessoa);
        (await pessoa.GetAsync("/api/autorizacao/concessoes")).StatusCode.Should().Be(HttpStatusCode.OK);
        await ConferirPerfilAsync(pessoa, concessao, false);
        JsonElement trilha = await LerAsync(pessoa, $"/api/autorizacao/concessoes/{concessao}/trilha");
        trilha.EnumerateArray().Select(e => e.GetProperty("tipo").GetProperty("codigo").GetString()).Should().Contain("ACEITE_DO_TERMO_NO_USO");
        await ConferirAsync(await EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Vigente!.Id)), HttpStatusCode.Conflict, "termo.sem_aceite_pendente");
    }

    private async Task ConferirRepeticaoAsync(HttpClient pessoa)
    {
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeiro = await EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Vigente!.Id), chave: chave);
        using HttpResponseMessage repetido = await EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Vigente.Id), chave: chave);
        primeiro.StatusCode.Should().Be(HttpStatusCode.Created);
        primeiro.Headers.Location.Should().BeNull();
        JsonElement aceite = JsonDocument.Parse(await primeiro.Content.ReadAsStringAsync()).RootElement;
        aceite.GetProperty("versaoId").GetGuid().Should().Be(Vigente.Id);
        aceite.GetProperty("numero").GetInt32().Should().Be(Vigente.Numero);
        aceite.GetProperty("resumo").GetString().Should().Be(Vigente.Resumo);
        aceite.GetProperty("concessoesCobertas").GetArrayLength().Should().Be(1);
        (await repetido.Content.ReadAsStringAsync()).Should().Be(await primeiro.Content.ReadAsStringAsync());
        repetido.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Aceitar_DuasRequisicoes_UmaRegistraEOutraRecusa()
    {
        await ConcederAsync();
        using HttpClient pessoa = Cliente(Betina);
        HttpResponseMessage[] respostas = await Task.WhenAll(
            EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Vigente!.Id)),
            EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Vigente.Id)));
        respostas.Select(static r => r.StatusCode).Should().BeEquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        await ConferirAsync(respostas.Single(static r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "termo.sem_aceite_pendente");
        foreach (HttpResponseMessage resposta in respostas)
        {
            resposta.Dispose();
        }
    }

    [Fact]
    public async Task Aceitar_VersaoInexistenteOuAntiga_Recusa()
    {
        await ConcederAsync();
        using HttpClient pessoa = Cliente(Betina);
        await ConferirAsync(await EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(Guid.NewGuid())), HttpStatusCode.NotFound, "termo.versao_nao_encontrada");
        Guid antiga = Vigente!.Id;
        await TermoNoHostDeTeste.PublicarSemExigirNovoAceiteAsync(Fixture.Factory.Services, "versão seguinte");
        await ConferirAsync(await EnviarAsync(pessoa, HttpMethod.Post, RotaDoAceite(antiga)), HttpStatusCode.Conflict, "termo.vigente_alterado");
    }

    [Fact]
    public async Task Listar_SemIdentidadeOuMidia_Recusa()
    {
        using HttpClient anonimo = NovoCliente();
        (await anonimo.GetAsync(Pendencias)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await EnviarAsync(anonimo, HttpMethod.Post, RotaDoAceite(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using HttpClient pessoa = Cliente(Betina);
        (await pessoa.GetAsync(Pendencias)).StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    private Task<Guid> ConcederAsync() => ConcessoesDeTeste.ConcederGovernancaAsync(
        Fixture.Factory.Services, Betina.ContaId.ToString(), TipoDeGovernanca.GestorDeAcessos, Betina.Email);

    private static string RotaDoAceite(Guid versaoId) => $"{RotaDoTermo}/versoes/{versaoId}/aceites";

    private static async Task<JsonElement> ListarAsync(HttpClient pessoa)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, Pendencias);
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Midia));
        return await CorpoAsync(await pessoa.SendAsync(pedido), HttpStatusCode.OK);
    }

    private static async Task ConferirPerfilAsync(HttpClient pessoa, Guid concessao, bool esperado)
    {
        JsonElement perfil = (await LerAsync(pessoa, "/api/profile/me")).GetProperty("perfis").EnumerateArray()
            .Single(p => p.GetProperty("concessaoId").GetGuid() == concessao);
        perfil.GetProperty("aguardaAceiteDoTermo").GetBoolean().Should().Be(esperado);
    }
}
