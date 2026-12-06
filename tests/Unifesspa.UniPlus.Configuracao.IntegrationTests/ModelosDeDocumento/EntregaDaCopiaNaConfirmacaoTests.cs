namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(EntregaDaCopia.Name)]
public sealed class EntregaDaCopiaNaConfirmacaoTests(EntregaDaCopiaFixture fixture)
{
    private const string Conta = "modelo.confirmacao.teste";
    private static readonly byte[] Pdf = "%PDF-1.4\n%%EOF\n"u8.ToArray();

    [Fact]
    public async Task Confirmar_ModeloAtivo_EntregaMensagemAoConsumidor()
    {
        using IDisposable instante = fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        (Guid modelo, ArquivoDoModeloDeDocumento arquivo) = await SemearAsync();
        PrepararStorage(arquivo);
        using HttpResponseMessage resposta = await ConfirmarAsync(modelo, arquivo.Id);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        await fixture.Factory.Acervo.AguardarAsync(arquivo.Id);
    }

    private async Task<(Guid Modelo, ArquivoDoModeloDeDocumento Arquivo)> SemearAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid tipo = TipoDocumentoDeTeste.Criar(db).Id;
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new($"Modelo {Guid.NewGuid():D}", null, tipo)).Value!;
        ArquivoDoModeloDeDocumento anterior = modelo.IniciarEnvio("DOCX", "anterior", fixture.Factory.Relogio, TimeSpan.Zero).Value!;
        modelo.RegistrarConfirmacao(anterior, 1, "hash", fixture.Factory.Relogio);
        modelo.Ativar(fixture.Factory.Relogio);
        modelo.ClearDomainEvents();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        db.ModelosDeDocumentoDoCadastro.Add(modelo);
        await db.SaveChangesAsync();
        return (modelo.Id, arquivo);
    }

    private void PrepararStorage(ArquivoDoModeloDeDocumento arquivo)
    {
        IArquivoArmazenadoStorage storage = fixture.Factory.Storage;
        storage.ObterInfoAsync(arquivo.ObjectKey, Arg.Any<CancellationToken>()).Returns(new InfoObjetoArmazenado(Pdf.Length, arquivo.TipoDeMidia));
        storage.AbrirLeituraAsync(arquivo.ObjectKey, Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(_ => new MemoryStream(Pdf));
    }

    private async Task<HttpResponseMessage> ConfirmarAsync(Guid modelo, Guid arquivo)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/configuracao/admin/modelos-documento/{modelo:D}/arquivos/{arquivo:D}/confirmacao", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(pedido);
    }
}
