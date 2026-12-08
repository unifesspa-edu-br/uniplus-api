namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoHostCollection.Name)]
public sealed class AtomicidadeDaIdempotenciaHttpTests(MonolitoPostgresFixture fixture)
{
    private const string Rota = "/api/configuracao/admin/tipos-conceito";
    private const string Conta = "conta_teste_atomicidade";

    [Fact(DisplayName = "Falha da cifra desfaz a criação e permite repetir a chave")]
    public async Task Criar_CifraFalhaUmaVez_DesfazEPermiteRepeticao()
    {
        CifraDeTeste cifra = new() { FalharUmaVez = true };
        using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(cifra, new FakeTimeProvider(DateTimeOffset.UtcNow));
        using HttpClient cliente = await AtomicidadeHttp.ClienteAsync(host, Conta, PermissaoConfiguracao.TiposConceitoManter);
        string codigo = NovoCodigo();
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage falha = await PostarAsync(cliente, chave, codigo);
        falha.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        await ConferirQuantidadesAsync(codigo, chave, 0, 0);
        using HttpResponseMessage repetida = await PostarAsync(cliente, chave, codigo);
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        await ConferirQuantidadesAsync(codigo, chave, 1, 1);
    }

    [Fact(DisplayName = "Reserva em uso após três minutos recusa concorrentes e permite reprodução após confirmar")]
    public async Task Criar_CifraAguardando_ProtegeReservaEReproduzResposta()
    {
        CifraDeTeste cifra = new() { Aguardar = true };
        FakeTimeProvider relogio = new(DateTimeOffset.UtcNow);
        using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(cifra, relogio);
        using HttpClient cliente = await AtomicidadeHttp.ClienteAsync(host, Conta, PermissaoConfiguracao.TiposConceitoManter);
        string codigo = NovoCodigo();
        string chave = Guid.NewGuid().ToString();
        await ExecutarConcorrenciaAsync(cliente, cifra, relogio, chave, codigo);
    }

    private async Task ExecutarConcorrenciaAsync(HttpClient cliente, CifraDeTeste cifra, FakeTimeProvider relogio, string chave, string codigo)
    {
        Task<HttpResponseMessage> primeira = PostarAsync(cliente, chave, codigo);
        try
        {
            await ConferirDuranteEsperaAsync(cliente, cifra, relogio, chave, codigo);
        }
        finally { cifra.Liberar.TrySetResult(); }
        using HttpResponseMessage criada = await primeira;
        criada.StatusCode.Should().Be(HttpStatusCode.Created);
        await AtomicidadeHttp.ConferirReplayAsync(() => PostarAsync(cliente, chave, codigo), criada, HttpStatusCode.Created);
        await ConferirQuantidadesAsync(codigo, chave, 1, 1);
    }

    private async Task ConferirDuranteEsperaAsync(HttpClient cliente, CifraDeTeste cifra, FakeTimeProvider relogio, string chave, string codigo)
    {
        await cifra.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(30));
        relogio.Advance(TimeSpan.FromMinutes(3));
        await ConferirConcorrentesAsync(cliente, chave, codigo);
        await ConferirQuantidadesAsync(codigo, chave, 0, 1);
    }

    private static async Task ConferirConcorrentesAsync(HttpClient cliente, string chave, string codigo)
    {
        using HttpResponseMessage igual = await PostarAsync(cliente, chave, codigo);
        igual.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await igual.Content.ReadAsStringAsync()).Should().Contain("uniplus.idempotency.processing_conflict");
        using HttpResponseMessage diferente = await PostarAsync(cliente, chave, NovoCodigo());
        diferente.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await diferente.Content.ReadAsStringAsync()).Should().Contain("uniplus.idempotency.body_mismatch");
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(CifraDeTeste cifra, FakeTimeProvider relogio) =>
        fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UniPlus:Idempotency:PrazoDaCifra"] = "00:10:00",
            }));
            builder.ConfigureTestServices(services =>
            {
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(relogio));
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IUniPlusEncryptionService>(cifra));
            });
        });

    private static string NovoCodigo() => $"CT_{Guid.NewGuid():N}"[..15].ToUpperInvariant();

    private static Task<HttpResponseMessage> PostarAsync(HttpClient cliente, string chave, string codigo) =>
        AtomicidadeHttp.PostarAsync(cliente, Rota, chave, new
        {
            codigo,
            definicao = new { nome = "Conceito de teste", natureza = "NUMERICO", numerico = new { escalaMinima = 0, escalaMaxima = 10, casasDecimais = 2 } },
        });

    private async Task ConferirQuantidadesAsync(string codigo, string chave, int registros, int chaves)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT (SELECT count(*) FROM configuracao.tipos_conceito WHERE codigo = @codigo), (SELECT count(*) FROM plataforma.chaves_de_idempotencia WHERE chave = @chave)", conexao);
        comando.Parameters.AddWithValue("codigo", codigo);
        comando.Parameters.AddWithValue("chave", chave);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        leitor.GetInt64(0).Should().Be(registros);
        leitor.GetInt64(1).Should().Be(chaves);
    }

}
