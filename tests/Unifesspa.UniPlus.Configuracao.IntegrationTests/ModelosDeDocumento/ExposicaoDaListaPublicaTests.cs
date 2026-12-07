namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ExposicaoDaListaPublicaTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Conta = "pessoa.ficticia.modelo.3438";
    private const string Pessoa = "Pessoa Ficticia Modelo 3438";

    [Fact]
    public async Task Listar_ModeloComArquivoCopiado_NaoExpoeDadosInternos()
    {
        using IDisposable instante = ((ConfiguracaoEndpointFactory)fixture.Factory).Relogio.CongelarEm(
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        (string nome, string codigo, Guid modeloId, Guid arquivoId, string chave, string chavePendente) = await SemearAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await client.GetAsync(new Uri("/api/configuracao/modelos-documento", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        string corpo = await resposta.Content.ReadAsStringAsync();
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement modelo = json.RootElement.EnumerateArray().Single(x => x.GetProperty("nome").GetString() == nome);
        VerificarPropriedades(modelo, codigo);
        corpo.Should().NotContain(chave).And.NotContain(chavePendente).And.NotContain(Conta).And.NotContain(Pessoa).And.NotContain("situacao");
    }

    private static void VerificarPropriedades(JsonElement modelo, string codigo)
    {
        modelo.EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("nome", "descricao", "tipoDeDocumento", "codigoDoTipoDeDocumento", "arquivos");
        modelo.GetProperty("codigoDoTipoDeDocumento").GetString().Should().Be(codigo);
        modelo.GetProperty("arquivos")[0].EnumerateObject().Select(p => p.Name).Should().BeEquivalentTo("formato", "tamanhoEmBytes", "endereco");
    }

    private async Task<(string Nome, string Codigo, Guid ModeloId, Guid ArquivoId, string Chave, string ChavePendente)> SemearAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoDocumento tipo = await CriarTipoAsync(db);
        string nome = $"Modelo {Guid.NewGuid():D}";
        Guid id = await CadastrarAsync(nome, tipo.Id);
        ModeloDeDocumento modelo = await db.ModelosDeDocumentoDoCadastro.SingleAsync(m => m.Id == id);
        modelo.CreatedBy.Should().Be(Conta);
        TimeProvider relogio = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        ArquivoDoModeloDeDocumento arquivo = PrepararArquivo(modelo);
        await db.SaveChangesAsync();
        await new ModeloDeDocumentoRepository(db).MarcarCopiadoAoAcervoAsync(arquivo.Id, relogio.GetUtcNow(), default);
        return (nome, tipo.Codigo.Valor, id, arquivo.Id, arquivo.ObjectKeyConfirmado!, arquivo.ObjectKey);
    }

    private ArquivoDoModeloDeDocumento PrepararArquivo(ModeloDeDocumento modelo)
    {
        TimeProvider relogio = ((ConfiguracaoEndpointFactory)fixture.Factory).Relogio;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", relogio, TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        modelo.Ativar(relogio);
        return arquivo;
    }

    private static async Task<TipoDocumento> CriarTipoAsync(UniPlusDbContext db)
    {
        TipoDocumento tipo = TipoDocumentoDeTeste.Criar(db);
        await db.SaveChangesAsync();
        return tipo;
    }

    private async Task<Guid> CadastrarAsync(string nome, Guid tipo)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri("/api/configuracao/admin/modelos-documento", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add(TestAuthHandler.NameHeader, Pessoa);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { nome, descricao = (string?)null, tipoDeDocumentoId = tipo });
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        return await resposta.Content.ReadFromJsonAsync<Guid>();
    }

}
