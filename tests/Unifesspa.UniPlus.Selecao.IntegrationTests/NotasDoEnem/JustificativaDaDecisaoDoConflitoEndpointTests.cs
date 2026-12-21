namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Outbox.Cascading;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ConsultaDeConflitosDoRetornoEndpointTests;

[Collection(CascadingCollection.Name)]
public sealed class JustificativaDaDecisaoDoConflitoEndpointTests(CascadingFixture fixture)
{
    private const string Justificativa = "A escolha fictícia foi conferida com o documento de referência 4010.";

    [Fact]
    public async Task Decidir_ComJustificativa_NaoDevolveTextoNoPostEMostraNaConsultaDeQuemTemIdentificadores()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        string pessoa = await PrepararPessoaAsync(cenario, true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage post = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, pessoa);
        post.StatusCode.Should().Be(HttpStatusCode.OK, await post.Content.ReadAsStringAsync());
        using JsonDocument resposta = await LerAsync(post);
        resposta.RootElement.TryGetProperty("justificativa", out _).Should().BeFalse();
        await ConferirConsultasAsync(cliente, cenario, ocorrencia, pessoa, true);
    }

    [Fact]
    public async Task Consultar_SemPermissaoDeIdentificadores_OmiteJustificativaDaDecisao()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        string autora = await PrepararPessoaAsync(cenario, true);
        string pessoa = await PrepararPessoaAsync(cenario, false);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage post = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, autora);
        post.StatusCode.Should().Be(HttpStatusCode.OK, await post.Content.ReadAsStringAsync());
        await ConferirConsultasAsync(cliente, cenario, ocorrencia, pessoa, false);
    }

    [Fact]
    public async Task Consultar_ComJustificativa_RegistraUmAcessoPorInscricaoNaClasseIdentificador()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        string pessoa = await PrepararPessoaAsync(cenario, true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await DecidirNosDoisCursosAsync(cliente, cenario, ocorrencia, pessoa);
        using HttpResponseMessage resposta = await PessoaDaBancaDeTeste.ConsultarAsync(cliente, Rota(cenario), pessoa);
        using JsonDocument documento = await LerComSucessoAsync(resposta);
        JsonElement conflito = documento.RootElement.EnumerateArray().Single();
        conflito.GetProperty("cursos").EnumerateArray().Should().OnlyContain(c => c.GetProperty("decisaoVigente").GetProperty("justificativa").GetString() == Justificativa);
        Guid inscricao = conflito.GetProperty("candidato").GetProperty("inscricaoId").GetGuid();
        ConferirRegistro(pessoa, inscricao);
    }

    [Fact]
    public async Task Consultar_ComJustificativa_NaoGravaOTextoEmLog()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        string pessoa = await PrepararPessoaAsync(cenario, true);
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage post = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, pessoa);
        post.StatusCode.Should().Be(HttpStatusCode.OK, await post.Content.ReadAsStringAsync());
        await ConferirConsultasAsync(cliente, cenario, ocorrencia, pessoa, true);
        logs.Mensagens.Should().NotBeEmpty().And.OnlyContain(mensagem => !mensagem.Contains(Justificativa, StringComparison.Ordinal));
    }

    private async Task<string> PrepararPessoaAsync(Cenario cenario, bool identificador)
    {
        string pessoa = await PessoaDaBancaDeTeste.PrepararPessoaAsync(fixture, cenario, lotes: true, identificador: identificador);
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, [PermissaoSelecao.NotasEnemResolverConflito.Codigo]);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, pessoa, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return pessoa;
    }

    private static async Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, Guid oferta, string pessoa)
    {
        string rota = $"{Rota(cenario)}/{ocorrencia}/cursos/{oferta}/decisoes";
        using HttpRequestMessage pedido = new(HttpMethod.Post, rota) { Content = JsonContent.Create(new { numeroDaLinha = 1, justificativa = Justificativa }) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, pessoa);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private static async Task DecidirNosDoisCursosAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, string pessoa)
    {
        using HttpResponseMessage primeira = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, pessoa);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        using HttpResponseMessage segunda = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, pessoa);
        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
    }

    private static async Task ConferirConsultasAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, string pessoa, bool visivel)
    {
        using HttpResponseMessage detalhe = await PessoaDaBancaDeTeste.ConsultarAsync(cliente, $"{Rota(cenario)}/{ocorrencia}", pessoa);
        using JsonDocument documento = await LerComSucessoAsync(detalhe);
        ConferirJustificativa(documento.RootElement, visivel);
        using HttpResponseMessage lista = await PessoaDaBancaDeTeste.ConsultarAsync(cliente, Rota(cenario), pessoa);
        using JsonDocument documentos = await LerComSucessoAsync(lista);
        ConferirJustificativa(documentos.RootElement.EnumerateArray().Single(), visivel);
    }

    private static void ConferirJustificativa(JsonElement conflito, bool visivel)
    {
        JsonElement decisao = conflito.GetProperty("cursos").EnumerateArray().Select(c => c.GetProperty("decisaoVigente")).Single(d => d.ValueKind == JsonValueKind.Object);
        decisao.TryGetProperty("justificativa", out JsonElement texto).Should().Be(visivel);
        if (visivel) texto.GetString().Should().Be(Justificativa);
    }

    private void ConferirRegistro(string pessoa, Guid inscricao)
    {
        RegistroDecisaoAcesso[] registros = fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Where(r =>
            r.AtorContaId == pessoa && r.InscricaoId == inscricao && r.Permissao == PermissaoSelecao.DadosIdentificadoresConsultar.Codigo && r.Permitido).ToArray();
        registros.Should().ContainSingle();
        registros[0].Sensibilidade.Should().BeEquivalentTo("IDENTIFICADOR");
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
