namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(EntregaDaCopia.Name)]
public sealed class EntregaDaCopiaNaAtivacaoTests(EntregaDaCopiaFixture fixture)
{
    private const string Conta = "modelo.entrega.teste";

    [Fact]
    public async Task Ativar_ComArquivoConfirmado_EntregaMensagemAoConsumidor()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, Guid arquivo) = await SemearAsync(confirmar: true);
        fixture.Factory.Acervo.Recebeu(arquivo).Should().BeFalse();
        using HttpResponseMessage resposta = await AtivarAsync(modelo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await fixture.Factory.Acervo.AguardarAsync(arquivo);
    }

    [Fact]
    public async Task Ativar_SemArquivoConfirmado_NaoEntregaMensagem()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, Guid arquivo) = await SemearAsync(confirmar: false);
        using HttpResponseMessage resposta = await AtivarAsync(modelo);
        resposta.IsSuccessStatusCode.Should().BeFalse();
        (await EnvelopesAsync(modelo)).Should().Be(0);
        fixture.Factory.Acervo.Recebeu(arquivo).Should().BeFalse();
    }

    [Fact]
    public async Task Ativar_AcervoFalha_ReentregaCopiaSemDesfazerAtivacao()
    {
        using IDisposable instante = Congelar();
        (Guid modelo, Guid arquivo) = await SemearAsync(confirmar: true);
        fixture.Factory.Acervo.Falhar(arquivo);
        using HttpResponseMessage resposta = await AtivarAsync(modelo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await fixture.Factory.Acervo.AguardarFalhaAsync(arquivo);
        await VerificarEstadoAsync(modelo, arquivo, copiado: false);
        fixture.Factory.Acervo.Restaurar(arquivo);
        await AguardarAsync(() => CopiaPersistidaAsync(arquivo));
        await VerificarEstadoAsync(modelo, arquivo, copiado: true);
    }

    private async Task VerificarEstadoAsync(Guid modeloId, Guid arquivoId, bool copiado)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = await db.ModelosDeDocumentoDoCadastro.Include(m => m.Arquivos).SingleAsync(m => m.Id == modeloId);
        ArquivoDoModeloDeDocumento arquivo = modelo.Arquivos.Single(a => a.Id == arquivoId);
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Ativo);
        arquivo.CopiadoAoAcervoEm.HasValue.Should().Be(copiado);
        fixture.Factory.Acervo.Recebeu(arquivoId).Should().Be(copiado);
        await VerificarListaPublicaAsync(modelo.Nome, arquivo, copiado);
    }

    private async Task VerificarListaPublicaAsync(string nome, ArquivoDoModeloDeDocumento arquivo, bool copiado)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await client.GetAsync(new Uri("/api/configuracao/modelos-documento", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        if (!copiado)
        {
            resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
            resposta.Headers.ETag.Should().BeNull();
        }
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] encontrados = json.RootElement.EnumerateArray().Where(x => x.GetProperty("nome").GetString() == nome).ToArray();
        VerificarLista(encontrados, arquivo, copiado);
    }

    private void VerificarLista(JsonElement[] encontrados, ArquivoDoModeloDeDocumento arquivo, bool copiado)
    {
        if (!copiado) { encontrados.Should().BeEmpty(); return; }
        encontrados.Should().ContainSingle();
        JsonElement[] arquivos = encontrados[0].GetProperty("arquivos").EnumerateArray().ToArray();
        arquivos.Should().ContainSingle();
        arquivos[0].GetProperty("endereco").GetString().Should().Be(fixture.Factory.Acervo.EnderecoDe(arquivo.ChaveNoAcervoPublico).ToString());
    }

    private async Task<bool> CopiaPersistidaAsync(Guid arquivo)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Set<ArquivoDoModeloDeDocumento>().AnyAsync(a => a.Id == arquivo && a.CopiadoAoAcervoEm != null);
    }

    internal static async Task AguardarAsync(Func<Task<bool>> condicao)
    {
        DateTime limite = DateTime.UtcNow.AddMinutes(3);
        while (DateTime.UtcNow < limite)
        {
            if (await condicao()) return;
            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
        throw new TimeoutException("A operação esperada não foi persistida.");
    }

    private IDisposable Congelar() => fixture.Factory.Relogio.CongelarEm(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private async Task<(Guid Modelo, Guid Arquivo)> SemearAsync(bool confirmar)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        if (confirmar)
        {
            modelo.EnviarParaVerificacao(arquivo, "etag");
            modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 42, new string('a', 64), fixture.Factory.Relogio.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        }
        await db.SaveChangesAsync();
        return (modelo.Id, arquivo.Id);
    }

    private async Task<HttpResponseMessage> AtivarAsync(Guid modelo)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/configuracao/admin/modelos-documento/{modelo:D}/ativacao", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(pedido);
    }

    private async Task<int> EnvelopesAsync(Guid modelo)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await db.Database.SqlQuery<int>($"""
            SELECT (SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes WHERE position(convert_to({modelo.ToString("D")}, 'UTF8') in body) > 0)
                 + (SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE position(convert_to({modelo.ToString("D")}, 'UTF8') in body) > 0)
                 + (SELECT count(*) FROM wolverine_queues.wolverine_queue_configuracao_modelos_ao_acervo WHERE position(convert_to({modelo.ToString("D")}, 'UTF8') in body) > 0) AS "Value"
            """).SingleAsync();
    }
}
