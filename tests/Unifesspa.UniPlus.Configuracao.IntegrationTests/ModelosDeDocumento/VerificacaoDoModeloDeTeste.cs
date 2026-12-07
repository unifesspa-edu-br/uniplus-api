namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Configuracao.API;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;
using Wolverine.Tracking;

internal sealed class VerificacaoDoModeloDeTeste(EntregaDaCopiaFixture fixture)
{
    private const string Conta = "modelo.verificacao.teste";
    private const string Rota = "/api/configuracao/admin/modelos-documento";

    public async Task<(Guid Modelo, ArquivoDoModeloDeDocumento Arquivo)> SemearAsync(bool emVerificacao = false, bool ativo = false)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        if (ativo) Ativar(modelo);
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        if (emVerificacao) modelo.EnviarParaVerificacao(arquivo, "etag");
        await db.SaveChangesAsync();
        return (modelo.Id, arquivo);
    }

    private void Ativar(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento anterior = modelo.IniciarEnvio("DOCX", "anterior.docx", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        modelo.EnviarParaVerificacao(anterior, "etag");
        modelo.RegistrarResultadoDaVerificacao(anterior.Id, 42, new string('a', 64), fixture.Factory.Relogio.GetUtcNow(), anterior.ChaveDefinitivaPrevista);
        modelo.Ativar(fixture.Factory.Relogio);
        modelo.ClearDomainEvents();
    }

    public async Task<(Guid Modelo, Guid Primeiro, Guid Segundo)> SemearDoisAsync()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = AcervoDosModelosDeTeste.Criar(db);
        ArquivoDoModeloDeDocumento primeiro = modelo.IniciarEnvio("PDF", "primeiro.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        ArquivoDoModeloDeDocumento segundo = modelo.IniciarEnvio("PDF", "segundo.pdf", fixture.Factory.Relogio, TimeSpan.FromHours(1)).Value!;
        await db.SaveChangesAsync();
        return (modelo.Id, primeiro.Id, segundo.Id);
    }

    public async Task ConferirAsync(Guid arquivo)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new ConferirVerificacaoDoArquivoDoModelo(arquivo));
    }

    public async Task<ArquivoDoModeloDeDocumento> LerArquivoAsync(Guid modeloId, Guid arquivoId)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = await db.ModelosDeDocumentoDoCadastro.AsNoTracking().Include(m => m.Arquivos).SingleAsync(m => m.Id == modeloId);
        return modelo.Arquivos.Single(a => a.Id == arquivoId);
    }

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, object? corpo = null)
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.ModelosDocumentoManter.Codigo);
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri($"{Rota}/{caminho}", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        return await client.SendAsync(pedido);
    }

    public Task<HttpResponseMessage> ConfirmarAsync(Guid modelo, Guid arquivo, string? etag) =>
        EnviarAsync(HttpMethod.Post, $"{modelo:D}/arquivos/{arquivo:D}/confirmacao", new { ETag = etag });

    public async Task EntregarAsync(ResultadoDaVerificacaoDeArquivo resultado)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.ResultadosConfiguracao).SendAsync(resultado);
    }

    public Task<ITrackedSession> RastrearAsync(Func<Task> acao) => fixture.Factory.Services.GetRequiredService<IHost>()
        .TrackActivity().IgnoreMessageType<ConferirVerificacaoDoArquivoDoModelo>()
        .Timeout(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync(_ => acao());

    public Task<ITrackedSession> RastrearEntregaAsync(Func<Task> acao) => fixture.Factory.Services.GetRequiredService<IHost>()
        .TrackActivity().IncludeExternalTransports().IgnoreMessageType<ConferirVerificacaoDoArquivoDoModelo>()
        .Timeout(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync(_ => acao());

    public Task AguardarReconferenciaAsync(Guid arquivo) =>
        EntregaDaCopiaNaAtivacaoTests.AguardarAsync(() => ReconferenciaAgendadaAsync(arquivo));

    private async Task<bool> ReconferenciaAgendadaAsync(Guid arquivo)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string fila = ConfiguracaoCodegenRegistration.FilaDeReconferenciaDoModelo.Replace('-', '_');
        string sql = $$"""
            SELECT count(*) = 1 AND bool_and(execution_time > {1}) AS "Value"
            FROM wolverine_queues.wolverine_queue_{{fila}}_scheduled
            WHERE position(convert_to({0}, 'UTF8') in body) > 0
            """;
        return await db.Database.SqlQueryRaw<bool>(sql, arquivo.ToString("D"), fixture.Factory.Relogio.GetUtcNow()).SingleAsync();
    }
}
