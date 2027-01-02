namespace Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class GestoresInstaladosAceitamOTermoNoPrimeiroAcessoNoHostTests : IAsyncLifetime, IAsyncDisposable
{
    private static readonly PedidosDeConcessaoTestBase.Persona PrimeiroGestorInstalado = new("gestor.primeiroacesso", "Gestor Primeiro Acesso", "gestor.primeiroacesso@uniplus-test.local");
    private static readonly PedidosDeConcessaoTestBase.Persona SegundoGestorInstalado = new("gestora.primeiroacesso", "Gestora Primeiro Acesso", "gestora.primeiroacesso@uniplus-test.local");
    private const string Rota = "/api/autorizacao/instalacao";
    private static readonly byte[] Pdf = [.. "%PDF-1.7 documento de designacao de teste"u8];

    // Parado no instante em que os testes começam, cortado no segundo porque o banco guarda com menos precisão:
    // um instante fixo no passado fica fora do prazo do e-mail na fila, e o servidor do relógio real o descarta.
    private static readonly TimeProvider Relogio = new RelogioFixo(AgoraCortadoNoSegundo());

    private static DateTimeOffset AgoraCortadoNoSegundo()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        return new DateTimeOffset(agora.UtcTicks - (agora.UtcTicks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
    }

    private readonly MonolitoDaInstalacaoFixture _ambiente = new();
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;

    public async Task InitializeAsync()
    {
        await _ambiente.InitializeAsync();
        _host = _ambiente.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(Relogio))));
        _ = _host.Services;
        await _ambiente.ProvisionarBucketsAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
        await _ambiente.DisposeAsync();
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    [Fact(DisplayName = "A instalação não registra aceite nem exceção ao termo")]
    public async Task Instalar_DoisGestores_NaoRegistraAceiteNemExcecao()
    {
        await ConferirAusenciaDeGestoresAsync();
        await InstalarAsync();
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.AceitesDoTermo.AsNoTracking().ToListAsync()).Should().BeEmpty();
        (await banco.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM autorizacao.termos_na_instalacao").SingleAsync()).Should().Be(0);
        (await banco.Concessoes.CountAsync(c => c.PerfilId == PerfisDeSistema.GestorDeAcessosId && c.RevogadaEm == null)).Should().Be(2);
    }

    [Fact(DisplayName = "Os dois gestores instalados aceitam o termo antes de gerir concessões")]
    public async Task Gerir_GestoresInstalados_ExigeAceiteERegistraEvidencia()
    {
        await ConferirAusenciaDeGestoresAsync();
        await InstalarAsync();
        using HttpClient primeiroGestor = Cliente(PrimeiroGestorInstalado);
        using HttpClient segundoGestor = Cliente(SegundoGestorInstalado);
        Guid versao = await PublicarAsync(primeiroGestor);
        await ConferirPendenciaERecusaAsync(primeiroGestor, PrimeiroGestorInstalado, versao);
        await ConferirPendenciaERecusaAsync(segundoGestor, SegundoGestorInstalado, versao);
        await ConferirGestorAsync(primeiroGestor, PrimeiroGestorInstalado, versao);
        await ConferirGestorAsync(segundoGestor, SegundoGestorInstalado, versao);
    }

    private async Task ConferirAusenciaDeGestoresAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Concessoes.AnyAsync(c => c.PerfilId == PerfisDeSistema.GestorDeAcessosId && c.RevogadaEm == null)).Should().BeFalse();
    }

    private HttpClient Cliente(PedidosDeConcessaoTestBase.Persona pessoa) =>
        CenarioDaRecusaAntesDaLeitura.Cliente(_host.CreateClient(), pessoa);

    private async Task InstalarAsync()
    {
        using HttpClient executor = Cliente(new("executor.primeiroacesso", "Executor Primeiro Acesso", "executor.primeiroacesso@uniplus-test.local"));
        executor.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, "uniplus-instalacao");
        (Guid id, Uri url) = await IniciarAsync(executor);
        string etag = await EnviarPdfAsync(url);
        using HttpResponseMessage confirmacao = await EnviarAsync(executor, HttpMethod.Post, $"{Rota}/{id}/documento/confirmacao", new { etag });
        confirmacao.StatusCode.Should().Be(HttpStatusCode.OK, await confirmacao.Content.ReadAsStringAsync());
        await VerificarDocumentoAsync(executor, id);
        using HttpResponseMessage codigo = await EnviarAsync(executor, HttpMethod.Post, $"{Rota}/{id}/codigo");
        codigo.StatusCode.Should().Be(HttpStatusCode.OK, await codigo.Content.ReadAsStringAsync());
        string valor = await AguardarCodigoAsync();
        using HttpResponseMessage resposta = await EnviarAsync(executor, HttpMethod.Post, $"{Rota}/confirmacao", new { codigo = valor });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<(Guid, Uri)> IniciarAsync(HttpClient executor)
    {
        object[] gestores = [Identidade(PrimeiroGestorInstalado), Identidade(SegundoGestorInstalado)];
        using HttpResponseMessage resposta = await EnviarAsync(executor, HttpMethod.Post, Rota,
            new { gestores, numeroDoDocumento = "SIPAC 4521/2026", tamanhoDoPdf = Pdf.Length });
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        return (json.RootElement.GetProperty("id").GetGuid(), new Uri(json.RootElement.GetProperty("urlDeEnvio").GetString()!, UriKind.Absolute));
    }

    private static object Identidade(PedidosDeConcessaoTestBase.Persona pessoa) =>
        new { emissor = TestAuthHandler.DefaultIssuer, contaId = pessoa.ContaId.ToString(), email = pessoa.Email, nome = pessoa.Nome };

    private static async Task<string> EnviarPdfAsync(Uri url)
    {
        using HttpClient cliente = new();
        using ByteArrayContent conteudo = new(Pdf);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        using HttpResponseMessage resposta = await cliente.PutAsync(url, conteudo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return resposta.Headers.ETag!.Tag;
    }

    private async Task VerificarDocumentoAsync(HttpClient executor, Guid id)
    {
        ResultadoDaVerificacaoDeArquivo resultado = new(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica,
            new string('a', 64), Pdf.Length, FormatoDoArquivo.Pdf);
        using IServiceScope escopo = _host.Services.CreateScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.ResultadosAutorizacao).SendAsync(resultado);
        for (int tentativa = 0; tentativa < 180; tentativa++)
        {
            using HttpResponseMessage resposta = await executor.GetAsync($"{Rota}/{id}");
            using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            if (json.RootElement.GetProperty("situacao").GetProperty("codigo").GetString() == "DOCUMENTO_VERIFICADO") return;
            await Task.Delay(250);
        }
        throw new TimeoutException("O documento não foi verificado.");
    }

    private async Task<string> AguardarCodigoAsync()
    {
        using HttpClient mailpit = new() { BaseAddress = _ambiente.ApiDoMailpit };
        for (int tentativa = 0; tentativa < 180; tentativa++)
        {
            JsonElement lista = await mailpit.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            foreach (JsonElement mensagem in lista.GetProperty("messages").EnumerateArray())
            {
                string? codigo = await ExtrairCodigoAsync(mailpit, mensagem.GetProperty("ID").GetString()!);
                if (codigo is not null) return codigo;
            }
            await Task.Delay(250);
        }
        throw new TimeoutException("O código da instalação não chegou.");
    }

    private static async Task<string?> ExtrairCodigoAsync(HttpClient mailpit, string id)
    {
        JsonElement mensagem = await mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{id}");
        string texto = mensagem.GetProperty("Text").GetString() ?? string.Empty;
        const string inicio = "código de confirmação é ";
        int posicao = texto.IndexOf(inicio, StringComparison.Ordinal);
        if (posicao < 0 || texto.Length < posicao + inicio.Length + 8) return null;
        return texto.Substring(posicao + inicio.Length, 8);
    }

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string rota, object? corpo = null) =>
        PedidosDeConcessaoTestBase.EnviarAsync(cliente, metodo, rota, corpo);

    private static async Task<Guid> PublicarAsync(HttpClient gestor)
    {
        using HttpResponseMessage resposta = await TermoNoHostTestBase.PublicarAsync(gestor, "primeira versão", null, true);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.GetProperty("numero").GetInt32().Should().Be(1);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private async Task ConferirPendenciaERecusaAsync(HttpClient gestor, PedidosDeConcessaoTestBase.Persona pessoa, Guid versao)
    {
        Guid concessao = await ObterConcessaoAsync(pessoa);
        using HttpRequestMessage consulta = new(HttpMethod.Get, "/api/autorizacao/aceites-pendentes");
        consulta.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.aceite-pendente.v1+json"));
        using HttpResponseMessage resposta = await gestor.SendAsync(consulta);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.EnumerateArray().Select(p => p.GetProperty("versao").GetProperty("id").GetGuid()).Should().Contain(versao);
        using HttpResponseMessage pendente = await gestor.GetAsync($"/api/autorizacao/concessoes/{concessao}");
        await CenarioDaRecusaAntesDaLeitura.ConferirRecusaAsync(pendente);
    }

    private async Task ConferirGestorAsync(HttpClient gestor, PedidosDeConcessaoTestBase.Persona pessoa, Guid versao)
    {
        Guid concessao = await ObterConcessaoAsync(pessoa);
        using HttpResponseMessage aceite = await EnviarAsync(gestor, HttpMethod.Post, $"/api/autorizacao/termos-de-responsabilidade/versoes/{versao}/aceites");
        aceite.StatusCode.Should().Be(HttpStatusCode.Created, await aceite.Content.ReadAsStringAsync());
        using HttpResponseMessage consulta = await gestor.GetAsync($"/api/autorizacao/concessoes/{concessao}");
        consulta.StatusCode.Should().Be(HttpStatusCode.OK, await consulta.Content.ReadAsStringAsync());
        await ConferirAceiteAsync(pessoa, versao);
    }

    private async Task<Guid> ObterConcessaoAsync(PedidosDeConcessaoTestBase.Persona pessoa)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string conta = pessoa.ContaId.ToString();
        return await banco.Concessoes.Where(c => c.PerfilId == PerfisDeSistema.GestorDeAcessosId && c.BeneficiarioContaId == conta)
            .Select(c => c.Id).SingleAsync();
    }

    private async Task ConferirAceiteAsync(PedidosDeConcessaoTestBase.Persona pessoa, Guid versaoId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string conta = pessoa.ContaId.ToString();
        AceiteDoTermoDeConfidencialidade aceite = await banco.AceitesDoTermo.AsNoTracking().SingleAsync(a => a.PessoaContaId == conta);
        VersaoDoTermoDeConfidencialidade versao = await banco.VersoesDoTermo.AsNoTracking().SingleAsync(v => v.Id == versaoId);
        aceite.PessoaEmissor.Should().Be(TestAuthHandler.DefaultIssuer);
        aceite.AceitoEm.Should().Be(Relogio.GetUtcNow());
        aceite.VersaoDoTermoDeConfidencialidadeId.Should().Be(versaoId);
        aceite.Numero.Should().Be(1);
        aceite.Resumo.Should().Be(versao.Resumo).And.NotBeNullOrWhiteSpace();
    }
}
