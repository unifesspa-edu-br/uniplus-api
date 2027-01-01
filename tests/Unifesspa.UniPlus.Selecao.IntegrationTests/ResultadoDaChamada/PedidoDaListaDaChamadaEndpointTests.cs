namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PedidoDaListaDaChamadaEndpointTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _dados = null!;
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        _dados = await ResultadoDaChamadaNoHostDeTeste.CriarComAssinantesAsync(fixture, AssinantesDoResultadoDeTeste.Lista,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        _host = api.Sobre(fixture).WithWebHostBuilder(static builder => builder.ConfigureServices(static services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAssinanteReader>(new AssinantesDoResultadoDeTeste()))));
        _publicacao = new(fixture, _dados, _host);
        await TiposDeAtoSeeder.SemearTiposAsync(fixture.Factory.Services,
            [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public async Task DisposeAsync()
    {
        await _dados.RemoverConcessoesAsync();
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task Pedir_ListaGerada_DevolveAceitoEDepoisPronto()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid id = await PedirSemGerarAsync(convocados.Chamada.Id);
        using HttpResponseMessage aceita = await PedirAsync(convocados.Chamada.Id);
        aceita.StatusCode.Should().Be(HttpStatusCode.Accepted);
        aceita.Headers.Location.Should().NotBeNull();
        (await aceita.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().Should().Be(id);
        await ConcluirAsync(id);
        using HttpResponseMessage pronta = await PedirAsync(convocados.Chamada.Id);
        pronta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await pronta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().Should().Be(id);
    }

    [Fact]
    public async Task Pedir_AvaliacaoPendente_Recusa()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 0);
        using HttpResponseMessage resposta = await PedirAsync(convocados.Chamada.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.resultado_da_chamada.avaliacao_pendente");
    }

    [Fact]
    public async Task Obter_LocationDoPedido_ConsultaDocumento()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid id = await PedirSemGerarAsync(convocados.Chamada.Id);
        using HttpResponseMessage pedido = await PedirAsync(convocados.Chamada.Id);
        using HttpResponseMessage resposta = await ConsultarAsync(pedido.Headers.Location!.ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid().Should().Be(id);
    }

    [Fact]
    public async Task Obter_DocumentoDeOutraChamada_Recusa()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste outra = await _publicacao.ConvocarAsync(2, 1, 1);
        Guid id = await PedirSemGerarAsync(primeira.Chamada.Id);
        using HttpResponseMessage resposta = await ConsultarAsync(_dados.Rota(outra.Chamada.Id) + $"/documentos-do-resultado/{id}");
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<HttpResponseMessage> ConsultarAsync(string endereco)
    {
        using HttpClient cliente = _host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, endereco);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        return await cliente.SendAsync(pedido);
    }

    private async Task<HttpResponseMessage> PedirAsync(Guid chamadaId)
    {
        using HttpClient cliente = _host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, _dados.Rota(chamadaId) + "/documentos-do-resultado");
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private async Task<Guid> PedirSemGerarAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        DefinirIdentidade(servicos, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        await using IDbContextTransaction transacao = await servicos.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        PedirListaDaChamadaCommand pedido = new(_dados.Processo.Id, _dados.Fase.Id, chamadaId, _dados.Preliminar.Id);
        (Result<Guid> resposta, _) = await PedirListaDaChamadaCommandHandler.Handle(pedido,
            servicos.GetRequiredService<ConferenciaDoPedidoDaLista>(), servicos.GetRequiredService<RegistroDoPedidoDoDocumento>(),
            servicos.GetRequiredService<IUserContext>(), servicos.GetRequiredService<TimeProvider>(),
            servicos.GetRequiredService<IUnitOfWork>(), CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await transacao.CommitAsync();
        return resposta.Value;
    }

    private static void DefinirIdentidade(IServiceProvider servicos, string conta)
    {
        DefaultHttpContext requisicao = new() { RequestServices = servicos };
        requisicao.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", conta), new Claim("iss", TestAuthHandler.DefaultIssuer), new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        servicos.GetRequiredService<IHttpContextAccessor>().HttpContext = requisicao;
    }

    private Task<bool> ConcluirAsync(Guid id) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.SingleAsync(d => d.Id == id);
        DocumentoAPublicar pdf = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Ods);
        db.AddRange(pdf, ods);
        bool concluido = documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, []),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, [])], documento.PedidoEm.AddSeconds(1));
        concluido.Should().BeTrue();
        await db.SaveChangesAsync();
        return concluido;
    });
}
