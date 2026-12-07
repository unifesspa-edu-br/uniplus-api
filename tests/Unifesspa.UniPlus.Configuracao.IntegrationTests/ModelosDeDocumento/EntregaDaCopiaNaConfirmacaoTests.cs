namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

[Collection(EntregaDaCopia.Name)]
public sealed class EntregaDaCopiaNaConfirmacaoTests(EntregaDaCopiaFixture fixture)
{
    private const string Conta = "modelo.confirmacao.teste";

    [Fact]
    public async Task Confirmar_ModeloAtivo_EntregaMensagemAoConsumidor()
    {
        using IDisposable instante = fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await SemearAsync();
        using HttpResponseMessage resposta = await ConfirmarAsync(modelo, arquivo.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        await EnviarResultadoAsync(arquivo.Id);
        await fixture.Factory.Acervo.AguardarAsync(arquivo.Id);
    }

    private async Task<(Guid Modelo, ArquivoDoModeloDeDocumento Arquivo)> SemearAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        Ativar(modelo);
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        await db.SaveChangesAsync();
        return (modelo.Id, arquivo);
    }

    private void Ativar(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento anterior = modelo.IniciarEnvio("DOCX", "anterior", fixture.Factory.Relogio, TimeSpan.Zero).Value!;
        modelo.EnviarParaVerificacao(anterior, "etag");
        modelo.RegistrarResultadoDaVerificacao(anterior.Id, 1, new string('a', 64), fixture.Factory.Relogio.GetUtcNow(), anterior.ChaveDefinitivaPrevista);
        modelo.Ativar(fixture.Factory.Relogio);
        modelo.ClearDomainEvents();
    }

    private async Task EnviarResultadoAsync(Guid arquivoId)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        ResultadoDaVerificacaoDeArquivo resultado = new(arquivoId, VeredictoDaVerificacao.Verificado,
            MotivoDaRecusa.NaoSeAplica, new string('a', 64), 42, FormatoDoArquivo.Pdf);
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.ResultadosConfiguracao).SendAsync(resultado);
    }

    private async Task<HttpResponseMessage> ConfirmarAsync(Guid modelo, Guid arquivo)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/configuracao/admin/modelos-documento/{modelo:D}/arquivos/{arquivo:D}/confirmacao", UriKind.Relative));
        pedido.Content = JsonContent.Create(new { ETag = "etag" });
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(pedido);
    }
}
