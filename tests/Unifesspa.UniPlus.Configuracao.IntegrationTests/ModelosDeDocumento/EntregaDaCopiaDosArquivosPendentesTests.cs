namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(EntregaDaCopia.Name)]
public sealed class EntregaDaCopiaDosArquivosPendentesTests(EntregaDaCopiaFixture fixture)
{
    [Fact]
    public async Task SolicitarCopia_ModeloAtivoMigrado_CopiaUmaVezEExibeNaListaPublica()
    {
        using IDisposable instante = fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        (Guid modeloId, Guid arquivoId, string nome) = await SemearAsync();
        await EnviarAsync();
        await fixture.Factory.Acervo.AguardarAsync(arquivoId);
        await AguardarCopiaPersistidaAsync(arquivoId);
        await EnviarAsync();
        fixture.Factory.Acervo.QuantidadeDeCopias(arquivoId).Should().Be(1);

        await ConferirListaEEstadoAsync(modeloId, arquivoId, nome);
    }

    private async Task ConferirListaEEstadoAsync(Guid modeloId, Guid arquivoId, string nome)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await client.GetAsync(new Uri("/api/configuracao/modelos-documento", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement modelo = json.RootElement.EnumerateArray().Single(x => x.GetProperty("nome").GetString() == nome);
        modelo.GetProperty("arquivos").EnumerateArray().Should().ContainSingle();
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento persistido = await db.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).SingleAsync(m => m.Id == modeloId);
        persistido.Arquivos.Single(a => a.Id == arquivoId).CopiadoAoAcervoEm.Should().NotBeNull();
    }

    private async Task<(Guid Modelo, Guid Arquivo, string Nome)> SemearAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid tipo = TipoDocumentoDeTeste.Criar(db).Id;
        string nome = $"Modelo {Guid.NewGuid():D}";
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new(nome, null, tipo)).Value!;
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), fixture.Factory.Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        modelo.Ativar(fixture.Factory.Relogio);
        db.ModelosDeDocumentoDoCadastro.Add(modelo);
        await db.SaveChangesAsync();
        return (modelo.Id, arquivo.Id, nome);
    }

    private async Task EnviarAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<ICommandBus>().Send(new SolicitarCopiaDosArquivosPendentesCommand())).IsSuccess.Should().BeTrue();
    }

    private async Task AguardarCopiaPersistidaAsync(Guid arquivoId)
    {
        DateTime limite = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < limite)
        {
            await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
            UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            if (await db.Set<ArquivoDoModeloDeDocumento>().AnyAsync(a => a.Id == arquivoId && a.CopiadoAoAcervoEm != null)) return;
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }
        throw new TimeoutException("A cópia não foi registrada.");
    }
}
